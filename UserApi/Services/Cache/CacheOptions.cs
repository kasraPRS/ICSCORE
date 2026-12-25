namespace UserApi.Services.Cache;

public sealed class CacheOptions
{
    public const string SectionName = "Redis";

    public bool Enabled { get; set; } = true;
    public string Provider { get; set; } = "Redis";
    public string ConnectionString { get; set; } = "localhost:6379";
    public string CoordinationConnectionString { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = "icscore";
    public string SchemaVersion { get; set; } = "v1";
    public int DefaultTtlMinutes { get; set; } = 10;
    public int TtlJitterPercent { get; set; } = 10;
    public int StampedeLockTimeoutMs { get; set; } = 2_000;
    public int ConnectTimeoutMs { get; set; } = 500;
    public int SyncTimeoutMs { get; set; } = 500;
    public int AsyncTimeoutMs { get; set; } = 500;
    public int ConnectRetry { get; set; } = 0;
    public bool AbortOnConnectFail { get; set; } = false;
    public int KeepAliveSeconds { get; set; } = 30;
    public bool FailureFallbackEnabled { get; set; } = true;

    // Application-level deadline. This bounds fallback latency even when the
    // Redis client is reconnecting and its internal timeout is not sufficient.
    public int MaxFailureDelayMs { get; set; } = 500;
    public int FailureCircuitBreakSeconds { get; set; } = 2;
    public int HealthTimeoutMs { get; set; } = 500;
    public bool SignalRBackplaneEnabled { get; set; } = true;
    public bool DistributedRateLimitingEnabled { get; set; } = true;
    public bool RateLimitFailClosedOnRedisFailure { get; set; } = true;
    public int OtpGenerateLimit { get; set; } = 5;
    public int OtpVerifyLimit { get; set; } = 10;
    public int RateLimitWindowSeconds { get; set; } = 60;
    public int ServiceAreaLookupTtlSeconds { get; set; } = 30;
    public bool RequireTls { get; set; }
    public bool RequireAclUser { get; set; }
    public string TlsCaCertificatePath { get; set; } = string.Empty;

    public string EffectiveCoordinationConnectionString =>
        string.IsNullOrWhiteSpace(CoordinationConnectionString)
            ? ConnectionString
            : CoordinationConnectionString;
}
