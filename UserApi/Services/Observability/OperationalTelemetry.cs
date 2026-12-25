using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace UserApi.Services.Observability;

public sealed class OperationalTelemetry : IDisposable
{
    public const string MeterName = "ICSCORE.UserApi";
    public const string ActivitySourceName = "ICSCORE.UserApi.Domain";

    private readonly Meter _meter = new(MeterName, "1.0.0");
    private readonly ActivitySource _activitySource = new(ActivitySourceName);
    private readonly Counter<long> _domainOperations;
    private readonly Histogram<double> _domainDuration;
    private long _authSessionsCreated;
    private long _authRotations;
    private long _authReuseDetections;
    private long _refundsCompleted;
    private long _orderTransitionsSucceeded;
    private long _orderTransitionsFailed;
    private long _outboxPublished;
    private long _outboxRetries;
    private long _outboxDeadLetters;

    public OperationalTelemetry()
    {
        _domainOperations = _meter.CreateCounter<long>(
            "icscore.domain.operations",
            description: "Count of completed domain operations.");
        _domainDuration = _meter.CreateHistogram<double>(
            "icscore.domain.operation.duration",
            unit: "ms",
            description: "Duration of domain operations.");
    }

    public Activity? StartActivity(string name) =>
        _activitySource.StartActivity(name, ActivityKind.Internal);

    public void RecordAuthSessionCreated() =>
        Record(ref _authSessionsCreated, "auth.session", "created");

    public void RecordAuthRotation() =>
        Record(ref _authRotations, "auth.refresh", "rotated");

    public void RecordAuthReuseDetected() =>
        Record(ref _authReuseDetections, "auth.refresh", "reuse_detected");

    public void RecordRefundCompleted(double durationMs)
    {
        Record(ref _refundsCompleted, "payment.refund", "completed");
        RecordDuration("payment.refund", durationMs, "completed");
    }

    public void RecordOrderTransition(double durationMs, bool succeeded)
    {
        if (succeeded)
            Record(ref _orderTransitionsSucceeded, "order.transition", "succeeded");
        else
            Record(ref _orderTransitionsFailed, "order.transition", "failed");
        RecordDuration("order.transition", durationMs, succeeded ? "succeeded" : "failed");
    }

    public void RecordOutboxPublished() =>
        Record(ref _outboxPublished, "outbox.dispatch", "published");

    public void RecordOutboxRetry() =>
        Record(ref _outboxRetries, "outbox.dispatch", "retry_scheduled");

    public void RecordOutboxDeadLetter() =>
        Record(ref _outboxDeadLetters, "outbox.dispatch", "dead_lettered");

    public OperationalMetricsSnapshot Snapshot() =>
        new(
            Interlocked.Read(ref _authSessionsCreated),
            Interlocked.Read(ref _authRotations),
            Interlocked.Read(ref _authReuseDetections),
            Interlocked.Read(ref _refundsCompleted),
            Interlocked.Read(ref _orderTransitionsSucceeded),
            Interlocked.Read(ref _orderTransitionsFailed),
            Interlocked.Read(ref _outboxPublished),
            Interlocked.Read(ref _outboxRetries),
            Interlocked.Read(ref _outboxDeadLetters),
            DateTime.UtcNow);

    public void Dispose()
    {
        _activitySource.Dispose();
        _meter.Dispose();
    }

    private void Record(ref long field, string operation, string outcome)
    {
        Interlocked.Increment(ref field);
        _domainOperations.Add(
            1,
            new KeyValuePair<string, object?>("operation", operation),
            new KeyValuePair<string, object?>("outcome", outcome));
    }

    private void RecordDuration(string operation, double durationMs, string outcome) =>
        _domainDuration.Record(
            durationMs,
            new KeyValuePair<string, object?>("operation", operation),
            new KeyValuePair<string, object?>("outcome", outcome));
}

public sealed record OperationalMetricsSnapshot(
    long AuthSessionsCreated,
    long AuthRefreshRotations,
    long AuthRefreshReuseDetections,
    long RefundsCompleted,
    long OrderTransitionsSucceeded,
    long OrderTransitionsFailed,
    long OutboxPublished,
    long OutboxRetriesScheduled,
    long OutboxDeadLetters,
    DateTime CapturedAtUtc);
