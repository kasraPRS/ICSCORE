using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.Models.Icsco;
using UserApi.Data;
using UserApi.Services.Icsco;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class IcscoModuleSecurityTests(PostgresFixture postgres)
{
    [Fact]
    public void Closed_manifest_rejects_unknown_execution_field()
    {
        const string json = """{"schemaVersion":1,"moduleId":"catalog","version":"1.0.0","artifactDigest":"sha256:0000000000000000000000000000000000000000000000000000000000000000","artifactType":"zip","compatibilityRange":"1.*","minimumInstallerVersion":"1.0","requestedCapabilities":[],"databaseScope":"module","runtimeProfile":"external-process","networkPolicyId":"deny","migrationPlanId":"none","migrationPlanDigest":"sha256:0000000000000000000000000000000000000000000000000000000000000000","provenanceUri":"https://example.test/p","signingKeyId":"key","expiresAt":"2030-01-01T00:00:00Z","packageFormatVersion":1,"publisher":"publisher","signatures":[],"preInstall":"/bin/sh"}""";
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SecureModuleManifest>(json));
    }

    [Fact]
    public void Capability_escalation_is_rejected_by_local_policy()
    {
        IcscoModuleOptions options = new()
        {
            ICSCOREVersion = "1.0.0", RequiredReleaseSignatures = 1,
            TrustPolicies = [new ModuleTrustPolicy { ModuleId = "catalog", AllowedVersions = ["1.*"], AllowedCapabilities = ["catalog.read"], AllowedArtifactTypes = ["zip"], AllowedRuntimeProfiles = ["external-process"], DatabaseScope = "module", ExpectedSourceRepositories = ["repo"], ExpectedBuilders = ["builder"] }]
        };
        LocalModuleTrustEvaluator evaluator = new(Options.Create(options));
        InstallIntent intent = new("r1", "catalog", "1.0.0", Digest, DateTimeOffset.UtcNow.AddHours(1), ["catalog.read", "pricing.write"], 1);
        SecureModuleManifest manifest = new(1, "catalog", "1.0.0", Digest, "zip", "1.*", "1.0", ["catalog.read", "pricing.write"], "module", "external-process", "deny", "none", Digest, "https://example.test/p", "key", DateTimeOffset.UtcNow.AddHours(1), 1, "publisher", []);
        ModuleSecurityDecision decision = evaluator.Evaluate(intent, manifest, new ProvenanceStatement(Digest, "repo", "revision", "builder", "workflow", DateTimeOffset.UtcNow, "catalog", "1.0.0", "", ""), DateTimeOffset.UtcNow);
        Assert.False(decision.Allowed); Assert.Contains(decision.Rejections, x => x.Code == "capabilities.not_allowed");
    }

    [Fact]
    public void Revoked_key_is_reported_as_a_specific_rejection()
    {
        IcscoModuleOptions options = new()
        {
            ICSCOREVersion = "1.0.0", RequiredReleaseSignatures = 1,
            TrustPolicies = [new ModuleTrustPolicy { ModuleId = "catalog", AllowedVersions = ["1.*"], AllowedCapabilities = [], AllowedArtifactTypes = ["zip"], AllowedRuntimeProfiles = ["external-process"], DatabaseScope = "module", ExpectedSourceRepositories = ["repo"], ExpectedBuilders = ["builder"] }],
            TrustedKeys = [new TrustedModuleKey { KeyId = "revoked", PublicKeyPem = "invalid", Publisher = "publisher", AllowedModuleIds = ["catalog"], ValidFrom = DateTimeOffset.UtcNow.AddDays(-1), ValidTo = DateTimeOffset.UtcNow.AddDays(1), Revoked = true }]
        };
        LocalModuleTrustEvaluator evaluator = new(Options.Create(options));
        InstallIntent intent = new("r2", "catalog", "1.0.0", Digest, DateTimeOffset.UtcNow.AddHours(1), [], 1);
        SecureModuleManifest manifest = new(1, "catalog", "1.0.0", Digest, "zip", "1.*", "1.0", [], "module", "external-process", "deny", "none", Digest, "https://example.test/p", "revoked", DateTimeOffset.UtcNow.AddHours(1), 1, "publisher", [new ModuleSignature("revoked", "AA==")]);
        ModuleSecurityDecision decision = evaluator.Evaluate(intent, manifest, new ProvenanceStatement(Digest, "repo", "revision", "builder", "workflow", DateTimeOffset.UtcNow, "catalog", "1.0.0", "", ""), DateTimeOffset.UtcNow);
        Assert.Contains(decision.Rejections, x => x.Code == "signing_key.revoked");
    }

    [Fact]
    public void Unsigned_provenance_is_rejected_even_when_its_identity_fields_match()
    {
        IcscoModuleOptions options = new()
        {
            ICSCOREVersion = "1.0.0", RequiredReleaseSignatures = 1,
            TrustPolicies = [new ModuleTrustPolicy { ModuleId = "catalog", AllowedVersions = ["1.*"], AllowedCapabilities = [],
                AllowedArtifactTypes = ["zip"], AllowedRuntimeProfiles = ["external-process"], DatabaseScope = "module",
                ExpectedSourceRepositories = ["repo"], ExpectedBuilders = ["builder"], ExpectedWorkflows = ["workflow"] }]
        };
        LocalModuleTrustEvaluator evaluator = new(Options.Create(options));
        InstallIntent intent = new("r3", "catalog", "1.0.0", Digest, DateTimeOffset.UtcNow.AddHours(1), [], 1);
        SecureModuleManifest manifest = new(1, "catalog", "1.0.0", Digest, "zip", "1.*", "1.0", [], "module", "external-process", "deny", "none", Digest, "https://example.test/p", "key", DateTimeOffset.UtcNow.AddHours(1), 1, "publisher", []);
        ProvenanceStatement provenance = new(Digest, "repo", "immutable-revision", "builder", "workflow", DateTimeOffset.UtcNow,
            "catalog", "1.0.0", "", "");

        ModuleSecurityDecision decision = evaluator.Evaluate(intent, manifest, provenance, DateTimeOffset.UtcNow);
        Assert.Contains(decision.Rejections, x => x.Code == "provenance.signing_key");
    }

    [Fact]
    public void Automatic_activation_requires_explicit_local_policy_approval()
    {
        IcscoModuleOptions options = new()
        {
            ICSCOREVersion = "1.0.0", RequiredReleaseSignatures = 1,
            TrustPolicies = [new ModuleTrustPolicy { ModuleId = "catalog", AllowedVersions = ["1.*"], AllowedCapabilities = [],
                AllowedArtifactTypes = ["zip"], AllowedRuntimeProfiles = ["external-process"], DatabaseScope = "module",
                ExpectedSourceRepositories = ["repo"], ExpectedBuilders = ["builder"], ExpectedWorkflows = ["workflow"], AllowAutomaticActivation = false }]
        };
        LocalModuleTrustEvaluator evaluator = new(Options.Create(options));
        InstallIntent intent = new("r4", "catalog", "1.0.0", Digest, DateTimeOffset.UtcNow.AddHours(1), [], 1);
        SecureModuleManifest manifest = new(1, "catalog", "1.0.0", Digest, "zip", "1.*", "1.0", [], "module", "external-process", "deny", "none", Digest, "https://example.test/p", "key", DateTimeOffset.UtcNow.AddHours(1), 1, "publisher", []);
        ModuleSecurityDecision decision = evaluator.Evaluate(intent, manifest,
            new ProvenanceStatement(Digest, "repo", "revision", "builder", "workflow", DateTimeOffset.UtcNow, "catalog", "1.0.0", "", ""), DateTimeOffset.UtcNow);
        Assert.Contains(decision.Rejections, x => x.Code == "policy.automatic_activation");
    }

    [Fact]
    public async Task Zip_slip_is_rejected_without_writing_outside_staging_directory()
    {
        IcscoModuleOptions options = new() { MaximumArchiveFiles = 10, MaximumArchiveBytes = 1024 };
        SecureModuleStager stager = new(Options.Create(options));
        await using MemoryStream archive = new();
        using (ZipArchive zip = new(archive, ZipArchiveMode.Create, leaveOpen: true))
        await using (StreamWriter writer = new(zip.CreateEntry("../escaped.txt").Open(), Encoding.UTF8)) await writer.WriteAsync("x");
        archive.Position = 0; string root = Path.Combine(Path.GetTempPath(), "icscore-module-test-" + Guid.NewGuid().ToString("N"));
        try { await Assert.ThrowsAsync<InvalidDataException>(() => stager.StageZipAsync(archive, root, CancellationToken.None)); Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(root)!, "escaped.txt"))); }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Archive_exceeding_unpacked_limit_is_rejected_while_streaming()
    {
        SecureModuleStager stager = new(Options.Create(new IcscoModuleOptions { MaximumArchiveFiles = 10, MaximumArchiveBytes = 8 }));
        await using MemoryStream archive = new();
        using (ZipArchive zip = new(archive, ZipArchiveMode.Create, leaveOpen: true))
        await using (StreamWriter writer = new(zip.CreateEntry("payload.txt").Open(), Encoding.UTF8)) await writer.WriteAsync("0123456789");
        archive.Position = 0; string root = Path.Combine(Path.GetTempPath(), "icscore-module-test-" + Guid.NewGuid().ToString("N"));
        try { await Assert.ThrowsAsync<InvalidDataException>(() => stager.StageZipAsync(archive, root, CancellationToken.None)); }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task External_runtime_activation_is_fail_closed_without_an_isolation_platform()
    {
        await Assert.ThrowsAsync<PlatformNotSupportedException>(() => ModuleRuntimeBroker.ActivateExternalRuntimeAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Gateway_accepts_only_active_installation_machine_credentials_with_granted_capability()
    {
        await using ApiDbContext db = postgres.CreateDbContext();
        string moduleId = "catalog-gateway-" + Guid.NewGuid().ToString("N");
        const string credential = "A1B2C3D4E5F60718293A4B5C6D7E8F90123456789ABCDEF0123456789ABCDEF0";
        var authorization = new VerifiedModuleInstallationAuthorization
        {
            InstallationRequestId = DateTime.UtcNow.Ticks, RequestId = "gateway-" + Guid.NewGuid().ToString("N"),
            ModuleId = moduleId, Version = "1.0.0", ArtifactDigest = Digest, ManifestDigest = Digest,
            VerifiedSignerSetJson = "[]", ProvenanceIdentityJson = "{}", EffectiveCapabilitiesJson = "[\"catalog.read\"]",
            RuntimeProfile = "dotnet-module-v1", DatabaseScope = "none", NetworkPolicy = "gateway-only-no-egress",
            ModuleCredentialHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(credential))).ToLowerInvariant(),
            RuntimeInstanceId = "instance-1", VerifiedAt = DateTimeOffset.UtcNow, ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(5)
        };
        db.VerifiedModuleInstallationAuthorizations.Add(authorization);
        await db.SaveChangesAsync();
        db.InstalledModules.Add(new InstalledModule { ModuleKey = moduleId, Version = "1.0.0", ActiveVersion = "1.0.0",
            ArtifactSha256 = Digest[7..], Status = "active", InstalledAt = DateTimeOffset.UtcNow, EffectiveCapabilitiesJson = "[\"catalog.read\"]",
            ActiveInstallationAuthorizationId = authorization.Id });
        await db.SaveChangesAsync();

        ModuleGatewayAuthorizer gateway = new(db);
        ModuleGatewayIdentity identity = await gateway.AuthenticateAndRequireAsync(authorization.Id, credential, "instance-1", "catalog.read", CancellationToken.None);
        Assert.Equal(moduleId, identity.ModuleId);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            gateway.AuthenticateAndRequireAsync(authorization.Id, credential, "instance-1", "pricing.write", CancellationToken.None));
    }

    private const string Digest = "sha256:0000000000000000000000000000000000000000000000000000000000000000";
}
