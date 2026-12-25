using Microsoft.EntityFrameworkCore;
using UserApi.Core.Interfaces.Orders;
using UserApi.Core.Models;
using UserApi.Core.Models.Orders;
using UserApi.Data;

namespace UserApi.Services.Orders;

public sealed class OrderExpirationJob
{
    private readonly ApiDbContext _db;
    private readonly IOrderStateMachine _stateMachine;
    private readonly ILogger<OrderExpirationJob> _logger;

    public OrderExpirationJob(
        ApiDbContext db,
        IOrderStateMachine stateMachine,
        ILogger<OrderExpirationJob> logger)
    {
        _db = db;
        _stateMachine = stateMachine;
        _logger = logger;
    }

    public async Task<int> ExpirePendingOrdersAsync(int batchSize = 100, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;
        var now = DateTime.UtcNow;
        var ids = await _db.CustomerOrders
            .AsNoTracking()
            .Where(x =>
                x.ExpiresAtUtc != null &&
                x.ExpiresAtUtc <= now &&
                x.Status != CustomerOrderStatus.Delivered &&
                x.Status != CustomerOrderStatus.Cancelled &&
                x.Status != CustomerOrderStatus.Expired &&
                x.PaymentStatus != "Paid")
            .OrderBy(x => x.ExpiresAtUtc)
            .Select(x => x.CustomerOrderId)
            .Take(Math.Clamp(batchSize, 1, 1000))
            .ToListAsync(ct);

        var transitioned = 0;
        var conflicted = 0;
        var failed = 0;

        foreach (var id in ids)
        {
            try
            {
                var result = await _stateMachine.TransitionAsync(
                    id,
                    new OrderTransitionContext
                    {
                        Trigger = OrderTransitionTrigger.OrderExpired,
                        ActorType = OrderActorType.BackgroundJob,
                        Reason = "Order payment window expired.",
                        IdempotencyKey = $"order:{id}:expire",
                        CorrelationId = $"order-expiration:{started:yyyyMMddHHmmss}"
                    },
                    ct);

                if (!result.IsIdempotentReplay)
                    transitioned++;
            }
            catch (Core.Exceptions.BusinessException ex) when (ex.Code.Contains("CONFLICT", StringComparison.OrdinalIgnoreCase))
            {
                conflicted++;
            }
            catch (Exception ex)
            {
                failed++;
                _logger.LogError(ex, "OrderExpirationFailed OrderId={OrderId}", id);
            }
        }

        _logger.LogInformation(
            "OrderExpirationSummary Scanned={Scanned} Eligible={Eligible} Transitioned={Transitioned} Conflicted={Conflicted} Failed={Failed} DurationMs={DurationMs}",
            ids.Count,
            ids.Count,
            transitioned,
            conflicted,
            failed,
            (DateTime.UtcNow - started).TotalMilliseconds);

        return transitioned;
    }
}
