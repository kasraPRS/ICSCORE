using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;

namespace UserApi.Services.Icsco;

public interface IModuleTrustEvaluator
{
    ModuleSecurityDecision Evaluate(InstallIntent intent, SecureModuleManifest manifest, ProvenanceStatement provenance,
        DateTimeOffset now);
}

public sealed class LocalModuleTrustEvaluator(IOptions<IcscoModuleOptions> options) : IModuleTrustEvaluator
{
    public ModuleSecurityDecision Evaluate(InstallIntent intent, SecureModuleManifest manifest, ProvenanceStatement provenance,
        DateTimeOffset now)
    {
        List<ModuleSecurityRejection> rejected = [];
        IcscoModuleOptions configuration = options.Value;
        ModuleTrustPolicy? policy = configuration.TrustPolicies.SingleOrDefault(x => x.ModuleId == intent.ModuleId);
        if (policy is null) rejected.Add(new("policy.module_not_allowed", "The module is not locally trusted."));
        if (intent.ExpiresAt <= now || manifest.ExpiresAt <= now) rejected.Add(new("metadata.expired", "Intent or manifest has expired."));
        if (!ValidId(intent.ModuleId) || intent.ModuleId != manifest.ModuleId || intent.Version != manifest.Version)
            rejected.Add(new("identity.mismatch", "Intent and manifest identity do not match."));
        // The desired-state intent binds the *transport archive* digest, which the
        // installer verifies before staging. A ZIP cannot contain its own final
        // archive digest, so the signed manifest/provenance bind the module payload
        // digest independently.
        if (!DigestEquals(manifest.ArtifactDigest, provenance.ArtifactDigest))
            rejected.Add(new("artifact.digest_mismatch", "Manifest and provenance do not bind the same module payload."));
        if (manifest.SchemaVersion != 1 || manifest.PackageFormatVersion != 1)
            rejected.Add(new("manifest.unsupported_schema", "Manifest or package schema is unsupported."));
        if (policy is not null)
        {
            if (!policy.AllowAutomaticActivation)
                rejected.Add(new("policy.automatic_activation", "Local policy requires an explicit reviewed activation for this module."));
            if (!policy.AllowedArtifactTypes.Contains(manifest.ArtifactType, StringComparer.Ordinal)) rejected.Add(new("policy.artifact_type", "Artifact type is not locally allowed."));
            if (!policy.AllowedRuntimeProfiles.Contains(manifest.RuntimeProfile, StringComparer.Ordinal)) rejected.Add(new("policy.runtime_profile", "Runtime profile is not locally allowed."));
            if (!string.Equals(policy.DatabaseScope, manifest.DatabaseScope, StringComparison.Ordinal)) rejected.Add(new("policy.database_scope", "Module database scope is not locally allowed."));
            if (!VersionAllowed(manifest.Version, policy.AllowedVersions)) rejected.Add(new("policy.version", "Module version is not locally allowed."));
            if (!policy.ExpectedSourceRepositories.Contains(provenance.SourceRepository, StringComparer.Ordinal) ||
                !policy.ExpectedBuilders.Contains(provenance.BuilderIdentity, StringComparer.Ordinal) ||
                !policy.ExpectedWorkflows.Contains(provenance.WorkflowIdentity, StringComparer.Ordinal))
                rejected.Add(new("provenance.identity", "Provenance does not match local source, builder or workflow policy."));
        }
        if (!Version.TryParse(manifest.MinimumInstallerVersion, out Version? minimum) || !Version.TryParse(configuration.ICSCOREVersion, out Version? current) || current < minimum)
            rejected.Add(new("compatibility.installer", "ICSCORE installer version is incompatible."));
        HashSet<string> requested = manifest.RequestedCapabilities.ToHashSet(StringComparer.Ordinal);
        if (!requested.SetEquals(intent.RequestedCapabilities)) rejected.Add(new("capabilities.intent_mismatch", "Intent and manifest capabilities differ."));
        HashSet<string> effective = policy is null ? [] : requested.Intersect(policy.AllowedCapabilities, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        if (!requested.SetEquals(effective)) rejected.Add(new("capabilities.not_allowed", "Requested capabilities exceed the local trust policy."));
        VerifyDelegatedSignatures(manifest, configuration, now, rejected);
        VerifyProvenance(provenance, manifest, configuration, now, rejected);
        return new ModuleSecurityDecision(rejected.Count == 0, rejected, effective);
    }

    private static void VerifyProvenance(ProvenanceStatement provenance, SecureModuleManifest manifest,
        IcscoModuleOptions options, DateTimeOffset now, ICollection<ModuleSecurityRejection> rejected)
    {
        if (provenance.BuildTimestamp == DateTimeOffset.MinValue || provenance.BuildTimestamp > now.AddMinutes(5) ||
            provenance.ModuleId != manifest.ModuleId || provenance.Version != manifest.Version ||
            !DigestEquals(provenance.ArtifactDigest, manifest.ArtifactDigest))
        {
            rejected.Add(new("provenance.binding", "Provenance does not bind the expected artifact and module identity."));
            return;
        }
        TrustedModuleKey? key = options.TrustedKeys.SingleOrDefault(x => x.KeyId == provenance.SignatureKeyId);
        if (key is null || key.Revoked || key.ValidFrom > now || key.ValidTo < now ||
            !key.AllowedModuleIds.Contains(manifest.ModuleId, StringComparer.Ordinal) ||
            !key.Roles.Contains("provenance", StringComparer.Ordinal))
        {
            rejected.Add(new("provenance.signing_key", "Provenance key is not a current locally delegated provenance signer."));
            return;
        }
        string payload = string.Join('\n', provenance.ArtifactDigest, provenance.SourceRepository, provenance.SourceRevision,
            provenance.BuilderIdentity, provenance.WorkflowIdentity, provenance.BuildTimestamp.ToUnixTimeSeconds(),
            provenance.ModuleId, provenance.Version);
        try
        {
            using RSA rsa = RSA.Create();
            rsa.ImportFromPem(ReadPublicKey(key));
            if (!rsa.VerifyData(Encoding.UTF8.GetBytes(payload), Convert.FromBase64String(provenance.SignatureBase64),
                    HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                rejected.Add(new("provenance.signature", "Provenance signature is invalid."));
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or ArgumentException)
        { rejected.Add(new("provenance.signature", "Provenance signature is invalid.")); }
    }

    private static void VerifyDelegatedSignatures(SecureModuleManifest manifest, IcscoModuleOptions options, DateTimeOffset now,
        ICollection<ModuleSecurityRejection> rejected)
    {
        if (!manifest.Signatures.Any(x => x.KeyId == manifest.SigningKeyId))
            rejected.Add(new("signature.manifest_key_mismatch", "Manifest signing key ID is not present in its signature set."));
        string payload = string.Join('\n', manifest.ModuleId, manifest.Version, manifest.ArtifactDigest, manifest.ArtifactType,
            manifest.SigningKeyId, manifest.ExpiresAt.ToUnixTimeSeconds(), manifest.MigrationPlanDigest, manifest.ProvenanceUri);
        int valid = 0;
        foreach (ModuleSignature signature in manifest.Signatures.DistinctBy(x => x.KeyId, StringComparer.Ordinal))
        {
            TrustedModuleKey? key = options.TrustedKeys.SingleOrDefault(x => x.KeyId == signature.KeyId);
            if (key is null) { rejected.Add(new("signing_key.unknown", $"Signing key '{signature.KeyId}' is not locally trusted.")); continue; }
            if (!string.Equals(key.Publisher, manifest.Publisher, StringComparison.Ordinal)) { rejected.Add(new("signing_key.publisher", $"Signing key '{signature.KeyId}' is not delegated to this publisher.")); continue; }
            if (key.Revoked) { rejected.Add(new("signing_key.revoked", $"Signing key '{signature.KeyId}' is revoked.")); continue; }
            if (key.ValidFrom > now || key.ValidTo < now) { rejected.Add(new("signing_key.expired", $"Signing key '{signature.KeyId}' is outside its validity period.")); continue; }
            if (!key.Roles.Contains("release", StringComparer.Ordinal)) { rejected.Add(new("signing_key.role", $"Signing key '{signature.KeyId}' lacks the release role.")); continue; }
            if (!key.AllowedModuleIds.Contains(manifest.ModuleId, StringComparer.Ordinal)) { rejected.Add(new("signing_key.module_scope", $"Signing key '{signature.KeyId}' is not delegated for this module.")); continue; }
            try
            {
                using RSA rsa = RSA.Create(); rsa.ImportFromPem(ReadPublicKey(key));
                if (rsa.VerifyData(Encoding.UTF8.GetBytes(payload), Convert.FromBase64String(signature.ValueBase64), HashAlgorithmName.SHA256,
                    RSASignaturePadding.Pkcs1)) valid++;
            }
            catch (CryptographicException) { }
            catch (FormatException) { }
        }
        if (valid < options.RequiredReleaseSignatures) rejected.Add(new("signature.threshold", "The required locally trusted release-signature threshold was not satisfied."));
    }

    private static bool ValidId(string moduleId) => moduleId.Length is > 0 and <= 80 && moduleId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.');
    private static string ReadPublicKey(TrustedModuleKey key)
    {
        if (!string.IsNullOrWhiteSpace(key.PublicKeyPem)) return key.PublicKeyPem;
        if (!string.IsNullOrWhiteSpace(key.PublicKeyPemPath) && Path.IsPathFullyQualified(key.PublicKeyPemPath) &&
            !key.PublicKeyPemPath.Contains("..", StringComparison.Ordinal) && File.Exists(key.PublicKeyPemPath))
            return File.ReadAllText(key.PublicKeyPemPath);
        throw new CryptographicException("Trusted public key material is unavailable.");
    }
    private static bool DigestEquals(string first, string second) => first.Length == 71 && second.Length == 71 &&
        first.StartsWith("sha256:", StringComparison.Ordinal) && second.StartsWith("sha256:", StringComparison.Ordinal) &&
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(first), Encoding.ASCII.GetBytes(second));
    private static bool VersionAllowed(string version, IEnumerable<string> ranges) => ranges.Any(range => range == version ||
        (range.EndsWith(".*", StringComparison.Ordinal) && version.StartsWith(range[..^1], StringComparison.Ordinal)));
}
