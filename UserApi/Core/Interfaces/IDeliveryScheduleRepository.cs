using UserApi.Core.Domain.Delivery.Entities;

namespace UserApi.Core.Interfaces;

public interface IDeliveryScheduleRepository
{
    Task<DeliveryPlanningPolicy> GetActivePolicyAsync(CancellationToken ct = default);
    Task<IReadOnlyList<DeliveryTimeWindow>> GetActiveTimeWindowsAsync(CancellationToken ct = default);
    Task EnsureSlotsForRangeAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<IReadOnlyList<DeliveryDaySlot>> GetDaySlotsAsync(DateOnly date, CancellationToken ct = default);
    Task<IReadOnlyList<(DateOnly Date, int AvailableCount)>> GetDatesWithAvailabilityAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken ct = default);
    Task<DeliveryDaySlot?> FindDaySlotAsync(DateOnly date, TimeOnly startTime, CancellationToken ct = default);
    Task<DeliveryDaySlot> GetOrCreateSlotForTimeAsync(DateOnly date, TimeOnly time, CancellationToken ct = default);
    Task<IReadOnlyList<DeliveryDaySlot>> LockDaySlotsAsync(
        IReadOnlyCollection<int> deliveryDaySlotIds,
        CancellationToken ct = default);
    Task ReleaseExpiredReservationsAsync(CancellationToken ct = default);
    Task CleanupInvalidDeliverySlotsAsync(CancellationToken ct = default);
    Task AddScheduleAsync(OrderDeliverySchedule schedule, CancellationToken ct = default);
    Task<OrderDeliverySchedule?> GetScheduleByOrderIdAsync(int customerOrderId, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
    Task<bool> IsBlackoutDateAsync(DateOnly date, CancellationToken ct = default);
}
