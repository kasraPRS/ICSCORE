using System.Text.Json;
using System.Text.Json.Serialization;

namespace UserApi.Services.Icsco;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record InstallIntent(string RequestId, string ModuleId, string Version, string ArtifactDigest,
    DateTimeOffset ExpiresAt, string[] RequestedCapabilities, long Revision);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SecureModuleManifest(int SchemaVersion, string ModuleId, string Version, string ArtifactDigest,
    string ArtifactType, string CompatibilityRange, string MinimumInstallerVersion, string[] RequestedCapabilities,
    string DatabaseScope, string RuntimeProfile, string NetworkPolicyId, string MigrationPlanId, string MigrationPlanDigest,
    string ProvenanceUri, string SigningKeyId, DateTimeOffset ExpiresAt, int PackageFormatVersion, string Publisher,
    ModuleSignature[] Signatures);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ModuleSignature(string KeyId, string ValueBase64);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ProvenanceStatement([property: JsonPropertyName("artifactDigest")] string ArtifactDigest, string SourceRepository, string SourceRevision,
    string BuilderIdentity, string WorkflowIdentity, DateTimeOffset BuildTimestamp, string ModuleId, string Version,
    string SignatureKeyId, string SignatureBase64);

public sealed record VerifiedModuleRuntimeRequest(long InstallationId);
public sealed record ModuleRuntimeInstance(string InstanceId, string Endpoint, string ModuleId, string Version,
    string RuntimeContractVersion, string ProtocolVersion);

public sealed record ModuleSecurityRejection(string Code, string Detail);
public sealed record ModuleSecurityDecision(bool Allowed, IReadOnlyList<ModuleSecurityRejection> Rejections,
    IReadOnlySet<string> EffectiveCapabilities);
