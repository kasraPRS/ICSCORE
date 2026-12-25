using System.Text.Json;
using UserApi.Core.Interfaces.Outbox;
using UserApi.Core.Models.Outbox;
using UserApi.Integration.Messaging;
using UserApi.Services.Outbox;

public sealed class OperationalAssignmentReadyHandler(IRabbitMqPublisher publisher) : IOutboxEventHandler
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EventType => OutboxEventTypes.OperationalAssignmentCompleted;
    public string Consumer => "icscore.kivo-assignment-handler";

    public Task HandleAsync(OutboxMessage message, CancellationToken ct = default)
    {
        var envelope = JsonSerializer.Deserialize<IntegrationEventEnvelope<JsonElement>>(message.PayloadJson, JsonOptions);
        if (envelope is null || envelope.Payload.ValueKind != JsonValueKind.Object ||
            envelope.EventId != message.EventId || envelope.EventType != message.EventType)
        {
            throw new InvalidOperationException("Invalid operational assignment envelope.");
        }

        return publisher.PublishAsync(
            routingKey: RabbitMqRoutingKeys.OperationalAssignmentReady,
            message: envelope,
            messageId: message.EventId.ToString("N"),
            ct: ct);
    }
}
