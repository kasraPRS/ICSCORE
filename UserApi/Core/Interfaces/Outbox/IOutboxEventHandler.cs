using UserApi.Core.Models.Outbox;

namespace UserApi.Core.Interfaces.Outbox;

public interface IOutboxEventHandler
{
    string EventType { get; }
    string Consumer { get; }
    Task HandleAsync(OutboxMessage message, CancellationToken ct = default);
}
