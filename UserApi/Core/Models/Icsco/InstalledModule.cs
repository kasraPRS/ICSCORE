namespace UserApi.Core.Models.Icsco;

public sealed class InstalledModule
{
    public long Id { get; set; }
    public string ModuleKey { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string ArtifactSha256 { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset InstalledAt { get; set; }
    public DateTimeOffset? LastHealthReportedAt { get; set; }
    public string? ActiveVersion { get; set; }
    public string? HighestTrustedVersion { get; set; }
    public long HighestTrustedRevision { get; set; }
    public string? EffectiveCapabilitiesJson { get; set; }
    public long? ActiveInstallationAuthorizationId { get; set; }
}

public sealed class ModuleMigration
{
    public long Id { get; set; }
    public long InstalledModuleId { get; set; }
    public string MigrationId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset AppliedAt { get; set; }
}

public sealed class ModuleInstallationRequest
{
    public long Id { get; set; }
    public string RequestId { get; set; } = string.Empty;
    public string ModuleId { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string ArtifactDigest { get; set; } = string.Empty;
    public string? ManifestDigest { get; set; }
    public string? SigningKeyId { get; set; }
    public long Revision { get; set; }
    public string State { get; set; } = string.Empty;
    public string? FailureCode { get; set; }
    public string? FailureDetail { get; set; }
    public int FailureCount { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

// Immutable record consumed by the privileged broker.  The broker receives only this record's database identity.
public sealed class VerifiedModuleInstallationAuthorization
{
    public long Id { get; set; }
    public long InstallationRequestId { get; set; }
    public string RequestId { get; set; } = string.Empty;
    public string ModuleId { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string ArtifactDigest { get; set; } = string.Empty;
    public string ManifestDigest { get; set; } = string.Empty;
    public string VerifiedSignerSetJson { get; set; } = string.Empty;
    public string ProvenanceIdentityJson { get; set; } = string.Empty;
    public string EffectiveCapabilitiesJson { get; set; } = string.Empty;
    public string RuntimeProfile { get; set; } = string.Empty;
    public string DatabaseScope { get; set; } = string.Empty;
    public string NetworkPolicy { get; set; } = string.Empty;
    public string? ModuleCredentialHash { get; set; }
    public string? RuntimeInstanceId { get; set; }
    public DateTimeOffset VerifiedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public bool Revoked { get; set; }
}
