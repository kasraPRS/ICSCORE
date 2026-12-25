using UserApi.Core.Interfaces.Outbox;

namespace UserApi.Services.Outbox;

public sealed class OutboxDispatchJob
{
    private readonly IOutboxDispatcher _dispatcher;

    public OutboxDispatchJob(IOutboxDispatcher dispatcher)
    {
        _dispatcher = dispatcher;
    }

    public Task<int> DispatchBatchAsync(CancellationToken ct = default) => _dispatcher.DispatchBatchAsync(ct);

    public Task<int> CleanupPublishedAsync(CancellationToken ct = default) => _dispatcher.CleanupPublishedAsync(ct);
}
