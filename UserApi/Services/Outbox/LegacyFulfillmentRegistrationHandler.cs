using System.Text.Json;
using UserApi.Core.Interfaces.Outbox;
using UserApi.Core.Models.Outbox;
using UserApi.Services.Orders;

namespace UserApi.Services.Outbox;

public sealed class LegacyFulfillmentRegistrationHandler(OrderRegistrationService orders) : IOutboxEventHandler
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EventType => OutboxEventTypes.FulfillmentRegistrationRequested;
    public string Consumer => "icscore.fulfillment-registration-handler";

    public Task HandleAsync(OutboxMessage message, CancellationToken ct = default)
    {
        var envelope = JsonSerializer.Deserialize<IntegrationEventEnvelope<FulfillmentRegistrationRequestedPayload>>(
            message.PayloadJson,
            JsonOptions);

        if (envelope?.Payload is null)
            throw new InvalidOperationException("Outbox payload could not be deserialized.");

        return orders.ProcessPendingPaidOrderAsync(envelope.Payload.OrderId, message.CorrelationId, ct);
    }
}
