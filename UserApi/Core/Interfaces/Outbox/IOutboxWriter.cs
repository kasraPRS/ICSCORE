using UserApi.Core.Models.Orders;
using UserApi.Core.Models.Outbox;
using UserApi.Core.Models.Payments;
using UserApi.Core.Models.DTOs.Fleet;

namespace UserApi.Core.Interfaces.Outbox;

public interface IOutboxWriter
{
    Task<OutboxMessage?> EnqueueMissionAssignmentAsync(
        MissionSnapshotDto snapshot,
        int eventVersion,
        string? correlationId,
        CancellationToken ct = default);

    Task<OutboxMessage?> EnqueueRefundCompletedAsync(
        PaymentTransaction payment,
        OrderRefund refund,
        string? correlationId,
        CancellationToken ct = default);
}
