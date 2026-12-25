using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Options;
using UserApi.Services.Observability;

namespace UserApi.Services.Cache;

public sealed class RedisCacheService : ICacheService
{
    private readonly IRedisStore _store;
    private readonly IRedisKeyFactory _keys;
    private readonly IRedisCacheSerializer _serializer;
    private readonly ICacheTtlPolicy _ttlPolicy;
    private readonly RedisTelemetry _telemetry;
    private readonly ILogger<RedisCacheService> _logger;
    private readonly TimeSpan _defaultExpiration;
    private readonly TimeSpan _operationTimeout;
    private readonly TimeSpan _stampedeLockTimeout;
    private readonly bool _failureFallbackEnabled;
    private readonly TimeSpan _circuitBreakDuration;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _singleFlight = new(StringComparer.Ordinal);
    private long _circuitOpenUntilUtcTicks;

    public RedisCacheService(
        IRedisStore store,
        IRedisKeyFactory keys,
        IRedisCacheSerializer serializer,
        ICacheTtlPolicy ttlPolicy,
        RedisTelemetry telemetry,
        IOptions<CacheOptions> options,
        ILogger<RedisCacheService> logger)
    {
        _store = store;
        _keys = keys;
        _serializer = serializer;
        _ttlPolicy = ttlPolicy;
        _telemetry = telemetry;
        _logger = logger;
        _defaultExpiration = TimeSpan.FromMinutes(Math.Max(1, options.Value.DefaultTtlMinutes));
        _operationTimeout = TimeSpan.FromMilliseconds(Math.Clamp(options.Value.MaxFailureDelayMs, 100, 5_000));
        _stampedeLockTimeout = TimeSpan.FromMilliseconds(Math.Clamp(options.Value.StampedeLockTimeoutMs, 100, 10_000));
        _failureFallbackEnabled = options.Value.FailureFallbackEnabled;
        _circuitBreakDuration = TimeSpan.FromSeconds(Math.Clamp(options.Value.FailureCircuitBreakSeconds, 1, 60));
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
    {
        var qualifiedKey = _keys.Qualify(key);
        if (IsCircuitOpen())
        {
            _telemetry.RecordFallback("circuit_open");
            return default;
        }

        var started = Stopwatch.GetTimestamp();
        try
        {
            var payload = await _store.GetAsync(qualifiedKey, ct).WaitAsync(_operationTimeout, ct);
            CloseCircuit();
            _telemetry.RecordLatency("get", Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            if (payload is null)
            {
                _telemetry.RecordMiss();
                return default;
            }

            var value = _serializer.Deserialize<T>(payload);
            _telemetry.RecordHit();
            return value;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            OpenCircuit();
            _telemetry.RecordFailure("get");
            _telemetry.RecordFallback("read_failure");
            _logger.LogWarning(ex, "Redis cache read failed. KeyFingerprint={KeyFingerprint}; falling back to the source of record", _keys.Fingerprint(qualifiedKey));
            if (!_failureFallbackEnabled) throw;
            return default;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? ttl = null, CancellationToken ct = default)
    {
        if (value is null) return;
        var qualifiedKey = _keys.Qualify(key);
        if (IsCircuitOpen())
        {
            _telemetry.RecordFallback("circuit_open");
            return;
        }

        var started = Stopwatch.GetTimestamp();
        try
        {
            var payload = _serializer.Serialize(value);
            await _store.SetAsync(
                qualifiedKey,
                payload,
                _ttlPolicy.ApplyJitter(ttl ?? _defaultExpiration),
                ct).WaitAsync(_operationTimeout, ct);
            CloseCircuit();
            _telemetry.RecordSet();
            _telemetry.RecordLatency("set", Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            OpenCircuit();
            _telemetry.RecordFailure("set");
            _telemetry.RecordFallback("write_failure");
            _logger.LogWarning(ex, "Redis cache set failed. KeyFingerprint={KeyFingerprint}", _keys.Fingerprint(qualifiedKey));
            if (!_failureFallbackEnabled) throw;
        }
    }

    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        var qualifiedKey = _keys.Qualify(key);
        if (IsCircuitOpen())
        {
            _telemetry.RecordFallback("circuit_open");
            return;
        }

        try
        {
            await _store.RemoveAsync(qualifiedKey, ct).WaitAsync(_operationTimeout, ct);
            CloseCircuit();
            _telemetry.RecordRemove();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            OpenCircuit();
            _telemetry.RecordFailure("remove");
            _telemetry.RecordFallback("invalidation_failure");
            _logger.LogWarning(ex, "Redis cache invalidation failed. KeyFingerprint={KeyFingerprint}", _keys.Fingerprint(qualifiedKey));
            if (!_failureFallbackEnabled) throw;
        }
    }

    public async Task<T?> GetOrSetAsync<T>(
        string key,
        Func<CancellationToken, Task<T?>> factory,
        TimeSpan? ttl = null,
        CancellationToken ct = default)
    {
        var cached = await GetAsync<T>(key, ct);
        if (cached is not null) return cached;

        var gate = _singleFlight.GetOrAdd(key, static _ => new SemaphoreSlim(1, 1));
        var acquired = await gate.WaitAsync(_stampedeLockTimeout, ct);
        if (!acquired)
        {
            _telemetry.RecordFallback("stampede_lock_timeout");
            return await factory(ct);
        }

        try
        {
            cached = await GetAsync<T>(key, ct);
            if (cached is not null) return cached;

            var value = await factory(ct);
            if (value is not null)
                await SetAsync(key, value, ttl, ct);
            return value;
        }
        finally
        {
            gate.Release();
            _singleFlight.TryRemove(new KeyValuePair<string, SemaphoreSlim>(key, gate));
        }
    }

    private bool IsCircuitOpen() => DateTime.UtcNow.Ticks < Interlocked.Read(ref _circuitOpenUntilUtcTicks);

    private void OpenCircuit()
    {
        Interlocked.Exchange(ref _circuitOpenUntilUtcTicks, DateTime.UtcNow.Add(_circuitBreakDuration).Ticks);
        _telemetry.SetCircuitOpen(true);
    }

    private void CloseCircuit()
    {
        Interlocked.Exchange(ref _circuitOpenUntilUtcTicks, 0);
        _telemetry.SetCircuitOpen(false);
    }
}
