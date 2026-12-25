
using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace UserApi.Integration.Messaging;

public sealed class RabbitMqPublisher :
    IRabbitMqPublisher,
    IAsyncDisposable
{
    private readonly RabbitMqOptions _options;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private IConnection? _connection;
    private IChannel? _channel;

    private readonly JsonSerializerOptions _jsonOptions =
        new(JsonSerializerDefaults.Web);

    public RabbitMqPublisher(IOptions<RabbitMqOptions> options)
    {
        _options = options.Value;
    }

    private async Task EnsureConnectedAsync(CancellationToken ct)
    {
        if (_connection is null || !_connection.IsOpen)
        {
            if (_channel is not null)
            {
                await _channel.DisposeAsync();
                _channel = null;
            }

            if (_connection is not null)
            {
                await _connection.DisposeAsync();
                _connection = null;
            }

            var factory = new ConnectionFactory
            {
                HostName = _options.HostName,
                Port = _options.Port,
                UserName = _options.UserName,
                Password = _options.Password,
                VirtualHost = _options.VirtualHost,

                AutomaticRecoveryEnabled = true,
                TopologyRecoveryEnabled = true,
                ClientProvidedName = "ICSCORE-UserApi"
            };

            _connection = await factory.CreateConnectionAsync(ct);
        }

        if (_channel is null || !_channel.IsOpen)
        {
            if (_channel is not null)
            {
                await _channel.DisposeAsync();
                _channel = null;
            }

            var channelOptions = new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true);

            var channel = await _connection.CreateChannelAsync(channelOptions, ct);
            try
            {
                await channel.ExchangeDeclareAsync(
                    exchange: RabbitMqRoutingKeys.Exchange,
                    type: ExchangeType.Topic,
                    durable: true,
                    autoDelete: false,
                    cancellationToken: ct);
                _channel = channel;
            }
            catch
            {
                await channel.DisposeAsync();
                throw;
            }
        }
    }

    public async Task PublishAsync<T>(
        string routingKey,
        T message,
        string messageId,
        CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);

        try
        {
            await EnsureConnectedAsync(ct);

            var body = JsonSerializer.SerializeToUtf8Bytes(
                message,
                _jsonOptions);

            var properties = new BasicProperties
            {
                ContentType = "application/json",
                ContentEncoding = "utf-8",
                DeliveryMode = DeliveryModes.Persistent,
                MessageId = messageId,
                Type = typeof(T).Name
            };

            await _channel!.BasicPublishAsync(
                exchange: RabbitMqRoutingKeys.Exchange,
                routingKey: routingKey,
                mandatory: true,
                basicProperties: properties,
                body: body,
                cancellationToken: ct
            );
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
            await _channel.DisposeAsync();

        if (_connection is not null)
            await _connection.DisposeAsync();

        _lock.Dispose();
    }

}
