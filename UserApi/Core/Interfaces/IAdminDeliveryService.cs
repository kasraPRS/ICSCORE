using UserApi.Core.Models.DTOs.Delivery.Admin;

namespace UserApi.Core.Interfaces;

public interface IAdminDeliveryService
{
    Task<IReadOnlyList<AdminDeliveryPolicyDto>> GetPoliciesAsync(CancellationToken ct = default);
    Task<AdminDeliveryPolicyDto> UpdatePolicyAsync(
        UpdateDeliveryPolicyRequestDto request,
        string? userId,
        string? userEmail,
        CancellationToken ct = default);
    Task<AdminDeliveryPolicyDto> ActivatePolicyAsync(
        int id,
        string? userId,
        string? userEmail,
        CancellationToken ct = default);

    Task<IReadOnlyList<AdminTimeWindowDto>> GetTimeWindowsAsync(CancellationToken ct = default);
    Task<AdminTimeWindowDto> GetTimeWindowAsync(int id, CancellationToken ct = default);
    Task<AdminTimeWindowDto> CreateTimeWindowAsync(
        CreateTimeWindowRequestDto request,
        string? userId,
        string? userEmail,
        CancellationToken ct = default);
    Task<AdminTimeWindowDto> UpdateTimeWindowAsync(
        int id,
        UpdateTimeWindowRequestDto request,
        string? userId,
        string? userEmail,
        CancellationToken ct = default);
    Task DeleteTimeWindowAsync(
        int id,
        string? userId,
        string? userEmail,
        CancellationToken ct = default);

    Task<IReadOnlyList<AdminDaySlotDto>> GetSlotsAsync(AdminSlotFilterDto filter, CancellationToken ct = default);
    Task<AdminDaySlotDto> CloseSlotAsync(
        int id,
        string? userId,
        string? userEmail,
        CancellationToken ct = default);
    Task<AdminDaySlotDto> OpenSlotAsync(
        int id,
        string? userId,
        string? userEmail,
        CancellationToken ct = default);
    Task<AdminDaySlotDto> ChangeSlotCapacityAsync(
        int id,
        ChangeSlotCapacityRequestDto request,
        string? userId,
        string? userEmail,
        CancellationToken ct = default);

    Task<IReadOnlyList<AdminBlackoutDateDto>> GetBlackoutDatesAsync(CancellationToken ct = default);
    Task<AdminBlackoutDateDto> CreateBlackoutDateAsync(
        CreateBlackoutDateRequestDto request,
        string? userId,
        string? userEmail,
        CancellationToken ct = default);
    Task<AdminBlackoutDateDto> UpdateBlackoutDateAsync(
        int id,
        UpdateBlackoutDateRequestDto request,
        string? userId,
        string? userEmail,
        CancellationToken ct = default);
    Task DeleteBlackoutDateAsync(
        int id,
        string? userId,
        string? userEmail,
        CancellationToken ct = default);

    Task<IReadOnlyList<AdminReservationDto>> GetReservationsAsync(
        AdminReservationFilterDto filter,
        CancellationToken ct = default);
}
