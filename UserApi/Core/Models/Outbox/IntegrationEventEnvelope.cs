namespace UserApi.Core.Models.Outbox;

public sealed record IntegrationEventEnvelope<TPayload>(
    Guid EventId,
    string EventType,
    int SchemaVersion,
    DateTime OccurredAtUtc,
    string Producer,
    string AggregateType,
    string AggregateId,
    int? AggregateVersion,
    string? CorrelationId,
    string? CausationId,
    string? IdempotencyKey,
    string? TraceId,
    TPayload Payload);

public sealed record FulfillmentRegistrationRequestedPayload(
    int OrderId,
    string? UserId,
    decimal Amount,
    string Currency,
    string PaymentTransactionId);

public sealed record RefundCompletedPayload(
    long RefundId,
    int OrderId,
    Guid PaymentTransactionId,
    string UserId,
    decimal Amount,
    decimal TotalRefundedAmount,
    string Currency,
    string Status);


public sealed record MissionAssignmentEventEnvelope<TPayload>(
    Guid AssignmentId,
    Guid EventId,
    string? EventType,
    int EventVesrion,
    DateTime OccurredAtUtc,
    string Producer,
    string? TraceId,
    TPayload Payload
);