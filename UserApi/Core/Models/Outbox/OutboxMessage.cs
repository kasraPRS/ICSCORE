namespace UserApi.Core.Models.Outbox;

public sealed class OutboxMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EventId { get; set; } = Guid.NewGuid();
    public string EventType { get; set; } = "";
    public string Producer { get; set; } = "icscore.user-api";
    public string AggregateType { get; set; } = "";
    public string AggregateId { get; set; } = "";
    public int? AggregateVersion { get; set; }
    public string Destination { get; set; } = "";
    public string PayloadJson { get; set; } = "{}";
    public string? HeadersJson { get; set; }
    public string ContentType { get; set; } = "application/json";
    public int SchemaVersion { get; set; } = 1;
    public OutboxMessageStatus Status { get; set; } = OutboxMessageStatus.Pending;
    public int Priority { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime AvailableAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? NextAttemptAtUtc { get; set; }
    public DateTime? LastAttemptAtUtc { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public DateTime? FailedAtUtc { get; set; }
    public DateTime? DeadLetteredAtUtc { get; set; }
    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; } = 8;
    public string? LastErrorCode { get; set; }
    public string? LastErrorMessage { get; set; }
    public string? CorrelationId { get; set; }
    public string? CausationId { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? TraceId { get; set; }
    public string? LockedBy { get; set; }
    public DateTime? LockedAtUtc { get; set; }
    public DateTime? LockExpiresAtUtc { get; set; }

}
