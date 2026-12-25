using System.ComponentModel.DataAnnotations;

namespace UserApi.Configurations.Options;

public sealed class IcscoModuleOptions
{
    public const string SectionName = "IcscoModules";
    public bool Enabled { get; set; }
    [Range(1, 300)] public int DownloadTimeoutSeconds { get; set; } = 60;
    [Range(1, 10000)] public int MaximumArchiveFiles { get; set; } = 1000;
    [Range(1, 1073741824)] public long MaximumArchiveBytes { get; set; } = 104857600;
    [Range(1, 10)] public int RequiredReleaseSignatures { get; set; } = 2;
    public string ICSCOREVersion { get; set; } = "1.0.0";
    [Required] public string RuntimeBrokerSocketPath { get; set; } = "/run/icscore-module-broker/broker.sock";
    [Required] public string ArtifactRoot { get; set; } = "/var/lib/icscore/modules/artifacts";
    public int ReconcileIntervalSeconds { get; set; } = 60;
    public string[] AllowedArtifactRegistryHosts { get; set; } = [];
    // Explicitly local-only transport exception for the development compose/test profile.
    // This never enables itself outside an ASPNETCORE_ENVIRONMENT=Development process.
    public bool AllowDevelopmentArtifactRegistry { get; set; }
    public ModuleTrustPolicy[] TrustPolicies { get; set; } = [];
    public TrustedModuleKey[] TrustedKeys { get; set; } = [];
}

public sealed class ModuleTrustPolicy
{
    [Required] public string ModuleId { get; set; } = "";
    public string[] AllowedVersions { get; set; } = [];
    public string[] AllowedCapabilities { get; set; } = [];
    public string[] AllowedArtifactTypes { get; set; } = ["dotnet-service-v1"];
    public string[] AllowedRuntimeProfiles { get; set; } = ["dotnet-module-v1"];
    // First-party baseline: modules have no direct database credential.  A future direct-schema profile must be
    // explicitly reviewed and provisioned rather than inheriting database access from a permissive default.
    [Required] public string DatabaseScope { get; set; } = "none";
    public bool AllowAutomaticActivation { get; set; }
    public bool RequireLocalApprovalForDestructiveMigrations { get; set; } = true;
    public string[] ExpectedSourceRepositories { get; set; } = [];
    public string[] ExpectedBuilders { get; set; } = [];
    public string[] ExpectedWorkflows { get; set; } = [];
}

public sealed class TrustedModuleKey
{
    [Required] public string KeyId { get; set; } = "";
    [Required] public string PublicKeyPem { get; set; } = "";
    public string? PublicKeyPemPath { get; set; }
    [Required] public string Publisher { get; set; } = "";
    public string[] AllowedModuleIds { get; set; } = [];
    public string[] Roles { get; set; } = ["release"];
    public DateTimeOffset ValidFrom { get; set; }
    public DateTimeOffset ValidTo { get; set; }
    public bool Revoked { get; set; }
}
