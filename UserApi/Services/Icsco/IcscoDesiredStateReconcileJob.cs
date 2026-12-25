using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;

namespace UserApi.Services.Icsco;

public sealed record IcscoDesiredStateItem(Guid SubscriptionId, string ModuleKey, string Version, string ArtifactUri,
    string ArtifactSha256, string SignatureBase64, string? MinimumICSCOREVersion)
{
    // Accept the field already published by the independently deployed provider.
    [JsonPropertyName("minimumRotinioVersion")]
    public string? LegacyMinimumInstallerVersion { get; init; }
}

// Pull-only reconciliation: ICSCO declares desired state but never invokes an inbound installer. Metadata comes
// from the digest-verified archive and is evaluated locally before the privileged broker sees an installation ID.
public sealed class IcscoDesiredStateReconcileJob(IIcscoProviderClient provider, IIcscoModuleInstaller installer,
    ITrustedArtifactRegistryClient registry, IOptions<IcscoModuleOptions> options,
    ILogger<IcscoDesiredStateReconcileJob> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
    };

    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled) return;
        IcscoDesiredStateItem[] desired = await provider.Modules.GetAsync<IcscoDesiredStateItem[]>("desired-state", cancellationToken: cancellationToken)
            ?? [];

        foreach (IcscoDesiredStateItem item in desired)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                ValidateDesiredState(item);
                await using Stream artifact = await DownloadWithRetryAsync(item.ArtifactUri, cancellationToken);
                (SecureModuleManifest manifest, ProvenanceStatement provenance) = ReadPackageMetadata(artifact);
                if (manifest.ModuleId != item.ModuleKey || manifest.Version != item.Version)
                    throw new InvalidDataException("Desired state does not match the artifact package identity.");
                if (!Version.TryParse(options.Value.ICSCOREVersion, out Version? current) ||
                    !Version.TryParse(item.MinimumICSCOREVersion ?? item.LegacyMinimumInstallerVersion, out Version? minimum)
                    || current < minimum)
                    throw new InvalidDataException("Desired state requires a newer ICSCORE version.");

                // Item.ArtifactSha256 is the transport/archive digest.  It is deliberately not compared to
                // manifest.ArtifactDigest: a ZIP cannot contain its own final SHA-256 without an impossible
                // circular hash.  The installer verifies this archive digest before staging; the manifest and
                // provenance bind and sign the module payload identity independently.
                InstallIntent intent = new(
                    RequestIdFor(item),
                    item.ModuleKey, item.Version, "sha256:" + item.ArtifactSha256, manifest.ExpiresAt,
                    manifest.RequestedCapabilities, RevisionFor(item.Version));
                artifact.Position = 0;
                ModuleInstallationResult result = await installer.ReconcileAsync(intent, manifest, provenance, artifact,
                    Path.Combine(options.Value.ArtifactRoot, ".staging"), cancellationToken);
                if (result.State is not "Active")
                    logger.LogWarning("Desired module {ModuleId} {Version} was not activated: {Reasons}", item.ModuleKey,
                        item.Version, string.Join(", ", result.Rejections.Select(x => x.Code)));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex) when (ex is InvalidDataException or JsonException or CryptographicException or HttpRequestException)
            {
                // Package-specific failures don't abort the polling batch or cause unbounded retries.
                logger.LogWarning(ex, "Rejected desired module state for {ModuleId} {Version}.", item.ModuleKey, item.Version);
            }
        }
    }

    private static void ValidateDesiredState(IcscoDesiredStateItem item)
    {
        if (item.SubscriptionId == Guid.Empty || string.IsNullOrWhiteSpace(item.ModuleKey) || string.IsNullOrWhiteSpace(item.Version) ||
            item.ArtifactSha256.Length != 64 || !item.ArtifactSha256.All(Uri.IsHexDigit) || string.IsNullOrWhiteSpace(item.SignatureBase64))
            throw new InvalidDataException("ICSCO desired-state contains malformed module identity metadata.");
    }

    private static (SecureModuleManifest Manifest, ProvenanceStatement Provenance) ReadPackageMetadata(Stream artifact)
    {
        if (!artifact.CanSeek) throw new InvalidDataException("Downloaded artifact must be seekable.");
        artifact.Position = 0;
        using ZipArchive archive = new(artifact, ZipArchiveMode.Read, leaveOpen: true);
        ZipArchiveEntry[] manifests = archive.Entries.Where(x => x.FullName == "module.manifest.json").ToArray();
        ZipArchiveEntry[] provenances = archive.Entries.Where(x => x.FullName == "provenance.json").ToArray();
        if (manifests.Length != 1 || provenances.Length != 1)
            throw new InvalidDataException("Package must contain exactly one root manifest and provenance statement.");
        using Stream manifestStream = manifests[0].Open();
        using Stream provenanceStream = provenances[0].Open();
        SecureModuleManifest manifest = JsonSerializer.Deserialize<SecureModuleManifest>(manifestStream, Json)
            ?? throw new InvalidDataException("Package manifest is empty.");
        ProvenanceStatement provenance = JsonSerializer.Deserialize<ProvenanceStatement>(provenanceStream, Json)
            ?? throw new InvalidDataException("Package provenance is empty.");
        return (manifest, provenance);
    }

    private static long RevisionFor(string version)
    {
        if (!Version.TryParse(version, out Version? parsed) || parsed.Major < 0 || parsed.Minor < 0 || parsed.Build < -1 || parsed.Revision < -1)
            throw new InvalidDataException("Module version must be a non-negative numeric version.");
        checked { return (long)parsed.Major * 1_000_000_000L + (long)parsed.Minor * 1_000_000L + Math.Max(parsed.Build, 0) * 1_000L + Math.Max(parsed.Revision, 0); }
    }

    // Request ids are persisted in a 120-character unique column.  Keep the complete
    // desired-state identity in the digest so retries are idempotent without leaking
    // a variable-length module identity into that storage constraint.
    private static string RequestIdFor(IcscoDesiredStateItem item)
    {
        string identity = string.Join('\n', item.SubscriptionId.ToString("N"), item.ModuleKey, item.Version, item.ArtifactSha256);
        return "icsco-v3:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))).ToLowerInvariant();
    }

    private async Task<Stream> DownloadWithRetryAsync(string artifactUri, CancellationToken cancellationToken)
    {
        const int maximumAttempts = 3;
        for (int attempt = 1; ; attempt++)
        {
            try { return await registry.DownloadAsync(artifactUri, cancellationToken); }
            catch (HttpRequestException) when (attempt < maximumAttempts)
            {
                int baseDelayMilliseconds = 250 * (1 << (attempt - 1));
                await Task.Delay(TimeSpan.FromMilliseconds(baseDelayMilliseconds + Random.Shared.Next(0, 251)), cancellationToken);
            }
        }
    }
}
