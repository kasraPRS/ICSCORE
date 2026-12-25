using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.Models.Icsco;
using UserApi.Data;

namespace UserApi.Services.Icsco;

public interface IIcscoModuleInstaller
{
    Task<ModuleInstallationResult> ReconcileAsync(InstallIntent intent, SecureModuleManifest manifest,
        ProvenanceStatement provenance, Stream artifact, string stagingRoot, CancellationToken cancellationToken);
}

public sealed record ModuleInstallationResult(string ModuleId, string Version, string State,
    IReadOnlyList<ModuleSecurityRejection> Rejections);

// Desired-state reconciler. It never loads package code or invokes package-defined commands, scripts, SQL, or migrations.
public sealed class IcscoModuleInstaller(ApiDbContext db, IModuleTrustEvaluator trust, IModuleStager stager,
    IVerifiedModuleRuntimeBroker runtimeBroker, IOptions<IcscoModuleOptions> options,
    ILogger<IcscoModuleInstaller> logger) : IIcscoModuleInstaller
{
    private static readonly IReadOnlyDictionary<string, string[]> LocalPlans = new Dictionary<string, string[]>(StringComparer.Ordinal)
    { ["catalog"] = ["catalog-schema-v1"] };

    public async Task<ModuleInstallationResult> ReconcileAsync(InstallIntent intent, SecureModuleManifest manifest,
        ProvenanceStatement provenance, Stream artifact, string stagingRoot, CancellationToken cancellationToken)
    {
        ModuleInstallationRequest? prior = await db.ModuleInstallationRequests.SingleOrDefaultAsync(x => x.RequestId == intent.RequestId, cancellationToken);
        if (prior?.State == "Active")
        {
            // "Active" is a committed desired state, not proof that a transient local
            // container still exists (for example after Docker is restarted). Reconcile
            // the already verified authorization before declaring the module available.
            VerifiedModuleInstallationAuthorization? authorization = await db.VerifiedModuleInstallationAuthorizations
                .SingleOrDefaultAsync(x => x.InstallationRequestId == prior.Id && !x.Revoked && x.ExpiresAt > DateTimeOffset.UtcNow, cancellationToken);
            if (authorization is null)
                return new(prior.ModuleId, prior.Version, "Failed", [new("reconcile.active_authorization", "The active module no longer has a valid runtime authorization.")]);
            try
            {
                await runtimeBroker.HealthCheckAsync(authorization.Id, cancellationToken);
            }
            catch (HttpRequestException)
            {
                // Docker retains stopped containers by name. Remove that stale instance
                // before asking the broker to recreate the verified runtime.
                await runtimeBroker.RemoveAsync(authorization.Id, cancellationToken);
                await runtimeBroker.StartAsync(authorization.Id, cancellationToken);
                await runtimeBroker.HealthCheckAsync(authorization.Id, cancellationToken);
            }
            InstalledModule? active = await db.InstalledModules.SingleOrDefaultAsync(x => x.ActiveInstallationAuthorizationId == authorization.Id, cancellationToken);
            if (active is not null) { active.LastHealthReportedAt = DateTimeOffset.UtcNow; await db.SaveChangesAsync(cancellationToken); }
            return new(prior.ModuleId, prior.Version, prior.State, []);
        }
        if (prior is not null)
        {
            VerifiedModuleInstallationAuthorization? retainedAuthorization = await db.VerifiedModuleInstallationAuthorizations
                .SingleOrDefaultAsync(x => x.InstallationRequestId == prior.Id && !x.Revoked && x.ExpiresAt > DateTimeOffset.UtcNow,
                    cancellationToken);
            if (retainedAuthorization is not null)
            {
                // A power/network race may happen after the archive, signatures and runtime authorization have
                // all been committed, but before the first health probe. Retrying only this immutable, already
                // authorized installation is safe; it never reuses an unverified package or a different runtime.
                try
                {
                    ModuleRuntimeInstance started;
                    try { started = await runtimeBroker.HealthCheckAsync(retainedAuthorization.Id, cancellationToken); }
                    catch (HttpRequestException)
                    {
                        await runtimeBroker.RemoveAsync(retainedAuthorization.Id, cancellationToken);
                        started = await runtimeBroker.StartAsync(retainedAuthorization.Id, cancellationToken);
                        started = await runtimeBroker.HealthCheckAsync(retainedAuthorization.Id, cancellationToken);
                    }
                    if (started.ModuleId != intent.ModuleId || started.Version != intent.Version ||
                        started.RuntimeContractVersion != "1" || started.ProtocolVersion != "1")
                        return new(prior.ModuleId, prior.Version, "Failed",
                            [new("reconcile.runtime_identity", "Recovered runtime identity does not match its verified authorization.")]);

                    InstalledModule? recovered = await db.InstalledModules.SingleOrDefaultAsync(x => x.ModuleKey == intent.ModuleId, cancellationToken);
                    if (recovered is null) { recovered = new() { ModuleKey = intent.ModuleId }; db.Add(recovered); }
                    recovered.Version = intent.Version; recovered.ActiveVersion = intent.Version;
                    recovered.ArtifactSha256 = intent.ArtifactDigest[7..]; recovered.Status = "active";
                    recovered.InstalledAt = DateTimeOffset.UtcNow; recovered.LastHealthReportedAt = DateTimeOffset.UtcNow;
                    recovered.HighestTrustedRevision = intent.Revision; recovered.HighestTrustedVersion = intent.Version;
                    recovered.EffectiveCapabilitiesJson = retainedAuthorization.EffectiveCapabilitiesJson;
                    recovered.ActiveInstallationAuthorizationId = retainedAuthorization.Id;
                    prior.State = "Active"; prior.FailureCode = null; prior.FailureDetail = null; prior.UpdatedAt = DateTimeOffset.UtcNow;
                    await db.SaveChangesAsync(cancellationToken);
                    return new(prior.ModuleId, prior.Version, prior.State, []);
                }
                catch (HttpRequestException)
                {
                    return new(prior.ModuleId, prior.Version, "Failed",
                        [new("reconcile.runtime_recovery", "The verified local runtime is not yet reachable; reconciliation will retry.")]);
                }
            }
            // A failed download/staging attempt created no authority for a runtime. Remove
            // only that inert record so the same desired state remains safely retryable.
            db.Remove(prior);
            await db.SaveChangesAsync(cancellationToken);
        }
        DateTimeOffset now = DateTimeOffset.UtcNow; ModuleSecurityDecision decision = trust.Evaluate(intent, manifest, provenance, now);
        ModuleInstallationRequest request = new() { RequestId = intent.RequestId, ModuleId = intent.ModuleId, Version = intent.Version,
            ArtifactDigest = intent.ArtifactDigest, SigningKeyId = manifest.SigningKeyId, Revision = intent.Revision, State = "Discovered", ReceivedAt = now, UpdatedAt = now };
        db.Add(request);
        if (!decision.Allowed) { Reject(request, decision.Rejections, now); await db.SaveChangesAsync(cancellationToken); return new(intent.ModuleId, intent.Version, request.State, decision.Rejections); }
        await db.SaveChangesAsync(cancellationToken);
        InstalledModule? installed = await db.InstalledModules.SingleOrDefaultAsync(x => x.ModuleKey == intent.ModuleId, cancellationToken);
        if (installed is not null && (intent.Revision < installed.HighestTrustedRevision || intent.Revision == installed.HighestTrustedRevision && Compare(intent.Version, installed.HighestTrustedVersion) < 0))
        { ModuleSecurityRejection rejection = new("anti_downgrade", "Intent revision or version is older than locally trusted state."); Reject(request, [rejection], now); await db.SaveChangesAsync(cancellationToken); return new(intent.ModuleId, intent.Version, request.State, [rejection]); }
        long? runtimeAuthorizationId = null;
        try
        {
            request.State = "Downloaded";
            string digest = "sha256:" + Convert.ToHexString(await SHA256.HashDataAsync(artifact, cancellationToken)).ToLowerInvariant();
            if (!FixedEquals(digest, intent.ArtifactDigest)) throw new InvalidDataException("Artifact digest differs from the signed intent.");
            if (!artifact.CanSeek) throw new InvalidOperationException("Verified artifact stream must be seekable.");
            artifact.Position = 0;
            request.State = "Verified";
            string staged = await stager.StageZipAsync(artifact, stagingRoot, cancellationToken);
            MaterializeImmutableArtifact(staged, intent.ArtifactDigest, stagingRoot, options.Value.ArtifactRoot);
            request.State = "Staged";
            ValidatePlan(manifest, intent.ModuleId); request.State = "MigrationPreflight";
            VerifiedModuleInstallationAuthorization authorization = new()
            {
                InstallationRequestId = request.Id, RequestId = request.RequestId, ModuleId = intent.ModuleId, Version = intent.Version,
                ArtifactDigest = intent.ArtifactDigest, ManifestDigest = manifest.ArtifactDigest,
                VerifiedSignerSetJson = JsonSerializer.Serialize(manifest.Signatures.Select(x => x.KeyId).Distinct().Order()),
                ProvenanceIdentityJson = JsonSerializer.Serialize(provenance), EffectiveCapabilitiesJson = JsonSerializer.Serialize(decision.EffectiveCapabilities.Order()),
                RuntimeProfile = manifest.RuntimeProfile, DatabaseScope = manifest.DatabaseScope, NetworkPolicy = manifest.NetworkPolicyId,
                VerifiedAt = now, ExpiresAt = new[] { intent.ExpiresAt, manifest.ExpiresAt }.Min(), Revoked = false
            };
            db.Add(authorization); await db.SaveChangesAsync(cancellationToken);
            runtimeAuthorizationId = authorization.Id;
            await runtimeBroker.PrepareAsync(authorization.Id, cancellationToken); request.State = "RuntimePrepared";
            ModuleRuntimeInstance started = await runtimeBroker.StartAsync(authorization.Id, cancellationToken); request.State = "RuntimeStarted";
            ModuleRuntimeInstance healthy = await runtimeBroker.HealthCheckAsync(authorization.Id, cancellationToken);
            if (healthy.ModuleId != intent.ModuleId || healthy.Version != intent.Version || healthy.InstanceId != started.InstanceId ||
                healthy.RuntimeContractVersion != "1" || healthy.ProtocolVersion != "1")
                throw new InvalidDataException("Runtime health identity does not match the verified installation.");
            request.State = "HealthVerified"; request.UpdatedAt = DateTimeOffset.UtcNow;
            if (installed is null) { installed = new() { ModuleKey = intent.ModuleId }; db.Add(installed); }
            long? priorAuthorizationId = installed.ActiveInstallationAuthorizationId;
            installed.Version = intent.Version; installed.ActiveVersion = intent.Version; installed.ArtifactSha256 = intent.ArtifactDigest[7..]; installed.Status = "active"; installed.InstalledAt = now; installed.LastHealthReportedAt = DateTimeOffset.UtcNow;
            installed.HighestTrustedRevision = intent.Revision; installed.HighestTrustedVersion = intent.Version;
            installed.EffectiveCapabilitiesJson = JsonSerializer.Serialize(decision.EffectiveCapabilities.Order(StringComparer.Ordinal));
            installed.ActiveInstallationAuthorizationId = authorization.Id;
            request.State = "Active"; await db.SaveChangesAsync(cancellationToken); logger.LogInformation("Module {ModuleId} activation committed after verified runtime health.", intent.ModuleId);
            if (priorAuthorizationId is long oldAuthorizationId && oldAuthorizationId != authorization.Id)
            {
                // A superseded authorization must not remain usable by a local
                // gateway or be resurrected by a later desired-state pass.
                VerifiedModuleInstallationAuthorization? superseded = await db.VerifiedModuleInstallationAuthorizations
                    .SingleOrDefaultAsync(x => x.Id == oldAuthorizationId, cancellationToken);
                if (superseded is not null)
                {
                    superseded.Revoked = true;
                    await db.SaveChangesAsync(cancellationToken);
                }
                try { await runtimeBroker.StopAsync(oldAuthorizationId, cancellationToken); await runtimeBroker.RemoveAsync(oldAuthorizationId, cancellationToken); }
                catch (Exception cleanupError) { logger.LogWarning(cleanupError, "Old module runtime {InstallationId} could not be retired after routing switch.", oldAuthorizationId); }
            }
            return new(intent.ModuleId, intent.Version, request.State, []);
        }
        catch (Exception ex) when (ex is InvalidDataException or CryptographicException or InvalidOperationException)
        { try { if (runtimeAuthorizationId is long authorizationId) await runtimeBroker.RemoveAsync(authorizationId, cancellationToken); } catch { } ModuleSecurityRejection rejection = new("reconcile.failed", ex.Message); Reject(request, [rejection], DateTimeOffset.UtcNow); await db.SaveChangesAsync(cancellationToken); logger.LogWarning(ex, "Module {RequestId} failed safely", intent.RequestId); return new(intent.ModuleId, intent.Version, request.State, [rejection]); }
    }

    private static void ValidatePlan(SecureModuleManifest manifest, string moduleId)
    { if (manifest.MigrationPlanId == "none") return; if (!LocalPlans.TryGetValue(moduleId, out string[]? plans) || !plans.Contains(manifest.MigrationPlanId, StringComparer.Ordinal) || manifest.DatabaseScope != "module") throw new InvalidOperationException("Migration plan is not locally registered for the assigned module database scope."); }
    private static void Reject(ModuleInstallationRequest request, IReadOnlyList<ModuleSecurityRejection> errors, DateTimeOffset now)
    { request.State = request.FailureCount >= 2 ? "Quarantined" : "Failed"; request.FailureCount++; request.FailureCode = errors[0].Code; request.FailureDetail = errors[0].Detail; request.UpdatedAt = now; }
    private static int Compare(string version, string? highest) => Version.TryParse(version, out Version? left) && Version.TryParse(highest, out Version? right) ? left.CompareTo(right) : -1;
    private static bool FixedEquals(string first, string second) => first.Length == second.Length && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(first), Encoding.ASCII.GetBytes(second));

    // The broker mounts only this content-addressed directory.  A newly staged package is atomically moved into
    // place; an existing digest is never silently trusted because it may not originate from this verification run.
    private static void MaterializeImmutableArtifact(string staged, string digest, string stagingRoot, string artifactRoot)
    {
        string expectedStagingRoot = Path.GetFullPath(stagingRoot);
        string source = Path.GetFullPath(staged);
        if (!source.StartsWith(expectedStagingRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidDataException("Staged package path escapes its staging root.");
        if (!digest.StartsWith("sha256:", StringComparison.Ordinal) || digest.Length != 71)
            throw new InvalidDataException("Artifact digest is invalid.");
        string root = Path.GetFullPath(artifactRoot);
        if (!Path.IsPathFullyQualified(root) || artifactRoot.Contains("..", StringComparison.Ordinal))
            throw new InvalidDataException("Artifact root is unsafe.");
        string parent = Path.Combine(root, "sha256");
        string destination = Path.Combine(parent, digest[7..]);
        if (Directory.Exists(destination) || File.Exists(destination))
            throw new InvalidDataException("An immutable artifact already exists for this digest; manual recovery is required.");
        Directory.CreateDirectory(parent);
        try { Directory.Move(source, destination); }
        catch (IOException ex) { throw new InvalidOperationException("Verified artifact could not be atomically materialized on the runtime volume.", ex); }
    }
}
