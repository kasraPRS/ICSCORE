namespace UserApi.Core.Interfaces.Outbox;

public interface IOutboxDispatcher
{
    Task<int> DispatchBatchAsync(CancellationToken ct = default);
    Task<int> CleanupPublishedAsync(CancellationToken ct = default);
}
