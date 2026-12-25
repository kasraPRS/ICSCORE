namespace UserApi.Integration.Messaging;

public interface IRabbitMqPublisher
{
    Task PublishAsync<T>(
        string routingKey,
        T message,
        string messageId,
        CancellationToken ct = default);
}