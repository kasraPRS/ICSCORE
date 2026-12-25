using Microsoft.Extensions.Options;
using StackExchange.Redis;
using UserApi.Services.Observability;

namespace UserApi.Services.Cache;

public sealed class RedisConnectionProvider : IRedisConnectionProvider, IAsyncDisposable
{
    private readonly CacheOptions _options;
    private readonly ILogger<RedisConnectionProvider> _logger;
    private readonly RedisTelemetry? _telemetry;
    private readonly Lazy<Task<IConnectionMultiplexer>> _cacheConnection;
    private readonly Lazy<Task<IConnectionMultiplexer>> _coordinationConnection;

    public RedisConnectionProvider(
        IOptions<CacheOptions> options,
        ILogger<RedisConnectionProvider> logger,
        RedisTelemetry? telemetry = null)
    {
        _options = options.Value;
        _logger = logger;
        _telemetry = telemetry;
        _cacheConnection = new Lazy<Task<IConnectionMultiplexer>>(
            () => ConnectAsync(_options.ConnectionString, "cache"),
            LazyThreadSafetyMode.ExecutionAndPublication);
        _coordinationConnection = new Lazy<Task<IConnectionMultiplexer>>(
            () => UsesDedicatedCoordinationConnection
                ? ConnectAsync(_options.EffectiveCoordinationConnectionString, "coordination")
                : _cacheConnection.Value,
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public bool Enabled => _options.Enabled;
    public bool FallbackEnabled => _options.FailureFallbackEnabled;
    public bool UsesDedicatedCoordinationConnection =>
        !string.IsNullOrWhiteSpace(_options.CoordinationConnectionString) &&
        !string.Equals(
            _options.CoordinationConnectionString.Trim(),
            _options.ConnectionString.Trim(),
            StringComparison.Ordinal);

    public Task<IConnectionMultiplexer> GetConnectionAsync()
    {
        if (!Enabled)
            throw new InvalidOperationException("Redis is disabled.");
        return _cacheConnection.Value;
    }

    public Task<IConnectionMultiplexer> GetCoordinationConnectionAsync()
    {
        if (!Enabled)
            throw new InvalidOperationException("Redis is disabled.");
        return _coordinationConnection.Value;
    }

    public async Task<RedisDependencyHealth> CheckHealthAsync(CancellationToken ct = default)
    {
        if (!Enabled)
            return new RedisDependencyHealth(false, false, FallbackEnabled, "Disabled");

        try
        {
            return await CheckConnectionHealthAsync(GetConnectionAsync, FallbackEnabled, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis health probe failed; fallback availability is {FallbackEnabled}", FallbackEnabled);
            return new RedisDependencyHealth(true, false, FallbackEnabled, FallbackEnabled ? "Degraded" : "Unhealthy");
        }
    }

    public async Task<RedisDependencyHealth> CheckCoordinationHealthAsync(CancellationToken ct = default)
    {
        if (!Enabled)
            return new RedisDependencyHealth(false, false, false, "Disabled");

        try
        {
            return await CheckConnectionHealthAsync(
                GetCoordinationConnectionAsync,
                !_options.RateLimitFailClosedOnRedisFailure,
                ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis coordination health probe failed");
            return new RedisDependencyHealth(
                true,
                false,
                !_options.RateLimitFailClosedOnRedisFailure,
                _options.RateLimitFailClosedOnRedisFailure ? "Unhealthy" : "Degraded");
        }
    }

    public async ValueTask DisposeAsync()
    {
        var disposed = new HashSet<IConnectionMultiplexer>(ReferenceEqualityComparer.Instance);
        await DisposeConnectionAsync(_cacheConnection, disposed);
        await DisposeConnectionAsync(_coordinationConnection, disposed);
    }

    private async Task<IConnectionMultiplexer> ConnectAsync(string connectionString, string purpose)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException($"Redis {purpose} connection string is required when Redis is enabled.");

        var configuration = RedisConfigurationFactory.Create(connectionString, _options);
        configuration.AbortOnConnectFail = false;
        configuration.ConnectRetry = Math.Clamp(_options.ConnectRetry, 0, 10);
        configuration.ConnectTimeout = Math.Clamp(_options.ConnectTimeoutMs, 100, 10_000);
        configuration.SyncTimeout = Math.Clamp(_options.SyncTimeoutMs, 100, 10_000);
        configuration.AsyncTimeout = Math.Clamp(_options.AsyncTimeoutMs, 100, 10_000);
        configuration.KeepAlive = Math.Clamp(_options.KeepAliveSeconds, 10, 300);
        configuration.ReconnectRetryPolicy = new ExponentialRetry(250, 5_000);

        var connection = await ConnectionMultiplexer.ConnectAsync(configuration);
        connection.ConnectionFailed += (_, args) =>
        {
            _telemetry?.RecordFailure($"{purpose}_connection");
            _logger.LogWarning("Redis {Purpose} connection failed. FailureType={FailureType}", purpose, args.FailureType);
        };
        connection.ConnectionRestored += (_, args) =>
            _logger.LogInformation("Redis {Purpose} connection restored. FailureType={FailureType}", purpose, args.FailureType);
        return connection;
    }

    private async Task<RedisDependencyHealth> CheckConnectionHealthAsync(
        Func<Task<IConnectionMultiplexer>> connectionFactory,
        bool fallbackEnabled,
        CancellationToken ct)
    {
        var timeout = TimeSpan.FromMilliseconds(Math.Clamp(_options.HealthTimeoutMs, 100, 5_000));
        var connection = await connectionFactory().WaitAsync(timeout, ct);
        await connection.GetDatabase().PingAsync().WaitAsync(timeout, ct);
        return new RedisDependencyHealth(true, true, fallbackEnabled, "Healthy");
    }

    private static async Task DisposeConnectionAsync(
        Lazy<Task<IConnectionMultiplexer>> lazyConnection,
        HashSet<IConnectionMultiplexer> disposed)
    {
        if (!lazyConnection.IsValueCreated)
            return;

        try
        {
            var connection = await lazyConnection.Value;
            if (!disposed.Add(connection))
                return;
            await connection.CloseAsync(allowCommandsToComplete: false);
            connection.Dispose();
        }
        catch
        {
            // Connection creation failures have already been observed by callers.
        }
    }
}
