using System.Text.Json;
using UserApi.Core.Interfaces.Outbox;
using UserApi.Core.Models.Outbox;

namespace UserApi.Services.Outbox;

public sealed class RefundCompletedAuditHandler(
    ILogger<RefundCompletedAuditHandler> logger) : IOutboxEventHandler
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EventType => OutboxEventTypes.RefundCompleted;
    public string Consumer => "finance.refund-audit.v1";

    public Task HandleAsync(OutboxMessage message, CancellationToken ct = default)
    {
        var envelope = JsonSerializer.Deserialize<IntegrationEventEnvelope<RefundCompletedPayload>>(
            message.PayloadJson,
            JsonOptions)
            ?? throw new InvalidOperationException("Refund-completed outbox payload is invalid.");

        logger.LogInformation(
            "RefundCompletedPublished RefundId={RefundId} OrderId={OrderId} PaymentTransactionId={PaymentTransactionId} Amount={Amount} Currency={Currency} CorrelationId={CorrelationId}",
            envelope.Payload.RefundId,
            envelope.Payload.OrderId,
            envelope.Payload.PaymentTransactionId,
            envelope.Payload.Amount,
            envelope.Payload.Currency,
            envelope.CorrelationId);
        return Task.CompletedTask;
    }
}
