using System.Diagnostics.Metrics;

namespace UserApi.Services.Observability;

public sealed class RedisTelemetry : IDisposable
{
    private readonly Meter _meter = new("ICSCORE.UserApi.Redis", "1.0.0");
    private readonly Counter<long> _operations;
    private readonly Histogram<double> _latency;
    private long _hits;
    private long _misses;
    private long _sets;
    private long _removes;
    private long _failures;
    private long _fallbacks;
    private long _rateAllowed;
    private long _rateDenied;
    private long _circuitOpen;

    public RedisTelemetry()
    {
        _operations = _meter.CreateCounter<long>("icscore.redis.operations");
        _latency = _meter.CreateHistogram<double>("icscore.redis.operation.duration", "ms");
    }

    public void RecordHit() { Interlocked.Increment(ref _hits); Record("cache", "hit"); }
    public void RecordMiss() { Interlocked.Increment(ref _misses); Record("cache", "miss"); }
    public void RecordSet() { Interlocked.Increment(ref _sets); Record("cache", "set"); }
    public void RecordRemove() { Interlocked.Increment(ref _removes); Record("cache", "remove"); }
    public void RecordFailure(string operation) { Interlocked.Increment(ref _failures); Record(operation, "failure"); }
    public void RecordFallback(string reason) { Interlocked.Increment(ref _fallbacks); Record("fallback", reason); }
    public void RecordRateLimit(bool allowed)
    {
        if (allowed) Interlocked.Increment(ref _rateAllowed); else Interlocked.Increment(ref _rateDenied);
        Record("rate_limit", allowed ? "allowed" : "denied");
    }
    public void RecordLatency(string operation, double milliseconds) =>
        _latency.Record(milliseconds, new KeyValuePair<string, object?>("operation", operation));
    public void SetCircuitOpen(bool open) => Interlocked.Exchange(ref _circuitOpen, open ? 1 : 0);

    public RedisMetricsSnapshot Snapshot() => new(
        Interlocked.Read(ref _hits), Interlocked.Read(ref _misses), Interlocked.Read(ref _sets),
        Interlocked.Read(ref _removes), Interlocked.Read(ref _failures), Interlocked.Read(ref _fallbacks),
        Interlocked.Read(ref _rateAllowed), Interlocked.Read(ref _rateDenied), Interlocked.Read(ref _circuitOpen) == 1,
        DateTime.UtcNow);

    public void Dispose() => _meter.Dispose();

    private void Record(string operation, string outcome) => _operations.Add(
        1,
        new KeyValuePair<string, object?>("operation", operation),
        new KeyValuePair<string, object?>("outcome", outcome));
}

public sealed record RedisMetricsSnapshot(
    long Hits,
    long Misses,
    long Sets,
    long Removes,
    long Failures,
    long Fallbacks,
    long RateLimitAllowed,
    long RateLimitDenied,
    bool CircuitOpen,
    DateTime CapturedAtUtc);
