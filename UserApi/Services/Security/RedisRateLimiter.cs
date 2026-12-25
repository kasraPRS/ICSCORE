using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using UserApi.Services.Cache;
using UserApi.Services.Observability;

namespace UserApi.Services.Security;

public sealed class RedisRateLimiter : IDistributedRateLimiter
{
    private readonly IRedisRateLimitStore _store;
    private readonly IRedisKeyFactory _keys;
    private readonly IRedisConnectionProvider _connections;
    private readonly RedisTelemetry _telemetry;
    private readonly ILogger<RedisRateLimiter> _logger;
    private readonly CacheOptions _options;
    private readonly ConcurrentDictionary<string, LocalWindow> _localWindows = new(StringComparer.Ordinal);

    public RedisRateLimiter(
        IRedisRateLimitStore store,
        IRedisKeyFactory keys,
        IRedisConnectionProvider connections,
        RedisTelemetry telemetry,
        IOptions<CacheOptions> options,
        ILogger<RedisRateLimiter> logger)
    {
        _store = store;
        _keys = keys;
        _connections = connections;
        _telemetry = telemetry;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<RateLimitDecision> CheckAsync(
        string purpose,
        string subject,
        int limit,
        TimeSpan window,
        CancellationToken ct = default)
    {
        limit = Math.Max(1, limit);
        window = window <= TimeSpan.Zero ? TimeSpan.FromMinutes(1) : window;
        var subjectHash = _keys.HashScope(purpose, subject);
        var key = _keys.Create("identity", "rate-limit", purpose, subjectHash);

        if (_connections.Enabled && _options.DistributedRateLimitingEnabled)
        {
            try
            {
                var count = await _store.IncrementWithExpiryAsync(key, window, ct)
                    .WaitAsync(TimeSpan.FromMilliseconds(Math.Clamp(_options.MaxFailureDelayMs, 100, 5_000)), ct);
                var allowed = count <= limit;
                _telemetry.RecordRateLimit(allowed);
                return new RateLimitDecision(allowed, limit, count, window, true);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _telemetry.RecordFailure("rate_limit");
                if (_options.RateLimitFailClosedOnRedisFailure)
                {
                    _telemetry.RecordFallback("rate_limit_fail_closed");
                    _telemetry.RecordRateLimit(false);
                    _logger.LogWarning(
                        ex,
                        "Distributed rate limit unavailable. Purpose={Purpose}; denying request because fail-closed mode is enabled",
                        purpose);
                    return new RateLimitDecision(false, limit, limit + 1L, window, false);
                }

                _telemetry.RecordFallback("rate_limit_local");
                _logger.LogWarning(ex, "Distributed rate limit unavailable. Purpose={Purpose}; applying local fallback", purpose);
            }
        }

        var now = DateTime.UtcNow;
        var local = _localWindows.AddOrUpdate(
            key,
            _ => new LocalWindow(1, now.Add(window)),
            (_, current) => current.ExpiresAtUtc <= now
                ? new LocalWindow(1, now.Add(window))
                : current with { Count = current.Count + 1 });
        var localAllowed = local.Count <= limit;
        _telemetry.RecordRateLimit(localAllowed);
        return new RateLimitDecision(localAllowed, limit, local.Count, window, false);
    }

    private sealed record LocalWindow(long Count, DateTime ExpiresAtUtc);
}
