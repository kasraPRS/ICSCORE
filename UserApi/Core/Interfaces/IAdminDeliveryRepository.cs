using UserApi.Core.Domain.Delivery.Entities;
using UserApi.Core.Domain.Delivery.Enums;
using UserApi.Core.Models.DTOs.Delivery.Admin;

namespace UserApi.Core.Interfaces;

public interface IAdminDeliveryRepository
{
    Task<IReadOnlyList<AdminDeliveryPolicyDto>> GetPoliciesAsync(CancellationToken ct = default);
    Task<DeliveryPlanningPolicy?> GetPolicyByIdAsync(int id, CancellationToken ct = default);
    Task<DeliveryPlanningPolicy?> GetActivePolicyTrackedAsync(CancellationToken ct = default);
    Task DeactivateAllPoliciesAsync(CancellationToken ct = default);

    Task<IReadOnlyList<AdminTimeWindowDto>> GetTimeWindowsAsync(CancellationToken ct = default);
    Task<DeliveryTimeWindow?> GetTimeWindowByIdAsync(int id, CancellationToken ct = default);
    Task AddTimeWindowAsync(DeliveryTimeWindow window, CancellationToken ct = default);
    Task DeleteTimeWindowAsync(DeliveryTimeWindow window, CancellationToken ct = default);

    Task<IReadOnlyList<AdminDaySlotDto>> GetSlotsAsync(AdminSlotFilterDto filter, CancellationToken ct = default);
    Task<DeliveryDaySlot?> GetSlotByIdAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<AdminBlackoutDateDto>> GetBlackoutDatesAsync(CancellationToken ct = default);
    Task<DeliveryBlackoutDate?> GetBlackoutByIdAsync(int id, CancellationToken ct = default);
    Task AddBlackoutAsync(DeliveryBlackoutDate blackout, CancellationToken ct = default);
    Task DeleteBlackoutAsync(DeliveryBlackoutDate blackout, CancellationToken ct = default);
    Task<bool> IsBlackoutDateAsync(DateOnly date, CancellationToken ct = default);
    Task<IReadOnlyList<DeliveryBlackoutDate>> GetAllBlackoutsAsync(CancellationToken ct = default);

    Task<IReadOnlyList<AdminReservationDto>> GetReservationsAsync(
        AdminReservationFilterDto filter,
        CancellationToken ct = default);

    Task CloseSlotsForBlackoutAsync(DeliveryBlackoutDate blackout, CancellationToken ct = default);

    Task AddAuditLogAsync(DeliveryAuditLog log, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
