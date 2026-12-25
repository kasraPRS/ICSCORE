using System.Globalization;
using UserApi.Core.Domain.Delivery.Entities;
using UserApi.Core.Domain.Delivery.Enums;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces;
using UserApi.Core.Models.DTOs.Delivery.Admin;

namespace UserApi.Services;

public class AdminDeliveryService : IAdminDeliveryService
{
    private readonly IAdminDeliveryRepository _repository;

    public AdminDeliveryService(IAdminDeliveryRepository repository) =>
        _repository = repository;

    public Task<IReadOnlyList<AdminDeliveryPolicyDto>> GetPoliciesAsync(CancellationToken ct = default) =>
        _repository.GetPoliciesAsync(ct);

    public async Task<AdminDeliveryPolicyDto> UpdatePolicyAsync(
        UpdateDeliveryPolicyRequestDto request,
        string? userId,
        string? userEmail,
        CancellationToken ct = default)
    {
        ValidatePolicyRequest(request);

        var policy = await _repository.GetActivePolicyTrackedAsync(ct)
            ?? throw new BusinessException(DeliveryErrors.PolicyNotFound);

        var oldSnapshot = AdminDeliveryMapper.ToPolicyDto(policy);

        var deliveryTime = ParseTime(request.DefaultDeliveryTime);
        policy.Update(
            request.MinLeadTimeDays,
            request.MaxPlanningHorizonDays,
            request.DefaultPreviewSlotCount,
            request.DefaultIntervalDays,
            deliveryTime,
            request.ReservationHoldMinutes);

        if (request.IsActive)
            policy.Activate();
        else
            policy.Deactivate();

        await _repository.AddAuditLogAsync(
            DeliveryAuditLog.Create(
                DeliveryAuditAction.PolicyUpdated,
                nameof(DeliveryPlanningPolicy),
                policy.DeliveryPlanningPolicyId,
                userId,
                userEmail,
                AdminDeliveryMapper.Serialize(oldSnapshot),
                AdminDeliveryMapper.Serialize(AdminDeliveryMapper.ToPolicyDto(policy))),
            ct);

        await _repository.SaveChangesAsync(ct);
        return AdminDeliveryMapper.ToPolicyDto(policy);
    }

    public async Task<AdminDeliveryPolicyDto> ActivatePolicyAsync(
        int id,
        string? userId,
        string? userEmail,
        CancellationToken ct = default)
    {
        var policy = await _repository.GetPolicyByIdAsync(id, ct)
            ?? throw new BusinessException(DeliveryErrors.PolicyNotFound);

        await _repository.DeactivateAllPoliciesAsync(ct);
        policy.Activate();

        await _repository.AddAuditLogAsync(
            DeliveryAuditLog.Create(
                DeliveryAuditAction.PolicyActivated,
                nameof(DeliveryPlanningPolicy),
                policy.DeliveryPlanningPolicyId,
                userId,
                userEmail,
                null,
                AdminDeliveryMapper.Serialize(new { policy.DeliveryPlanningPolicyId })),
            ct);

        await _repository.SaveChangesAsync(ct);
        return AdminDeliveryMapper.ToPolicyDto(policy);
    }

    public Task<IReadOnlyList<AdminTimeWindowDto>> GetTimeWindowsAsync(CancellationToken ct = default) =>
        _repository.GetTimeWindowsAsync(ct);

    public async Task<AdminTimeWindowDto> GetTimeWindowAsync(int id, CancellationToken ct = default)
    {
        var window = await _repository.GetTimeWindowByIdAsync(id, ct)
            ?? throw new BusinessException(DeliveryErrors.TimeWindowNotFound);

        return AdminDeliveryMapper.ToTimeWindowDto(window);
    }

    public async Task<AdminTimeWindowDto> CreateTimeWindowAsync(
        CreateTimeWindowRequestDto request,
        string? userId,
        string? userEmail,
        CancellationToken ct = default)
    {
        ValidateTimeWindowRequest(request);

        var window = DeliveryTimeWindow.Create(
            ParseTime(request.StartTime),
            ParseTime(request.EndTime),
            request.Name,
            request.Capacity,
            request.DisplayOrder,
            request.NameEn);

        if (!request.IsActive)
            window.Deactivate();

        await _repository.AddTimeWindowAsync(window, ct);

        await _repository.AddAuditLogAsync(
            DeliveryAuditLog.Create(
                DeliveryAuditAction.TimeWindowCreated,
                nameof(DeliveryTimeWindow),
                window.DeliveryTimeWindowId,
                userId,
                userEmail,
                null,
                AdminDeliveryMapper.Serialize(AdminDeliveryMapper.ToTimeWindowDto(window))),
            ct);

        await _repository.SaveChangesAsync(ct);
        return AdminDeliveryMapper.ToTimeWindowDto(window);
    }

    public async Task<AdminTimeWindowDto> UpdateTimeWindowAsync(
        int id,
        UpdateTimeWindowRequestDto request,
        string? userId,
        string? userEmail,
        CancellationToken ct = default)
    {
        ValidateTimeWindowRequest(request);

        var window = await _repository.GetTimeWindowByIdAsync(id, ct)
            ?? throw new BusinessException(DeliveryErrors.TimeWindowNotFound);

        var oldSnapshot = AdminDeliveryMapper.ToTimeWindowDto(window);

        window.Update(
            ParseTime(request.StartTime),
            ParseTime(request.EndTime),
            request.Name,
            request.Capacity,
            request.DisplayOrder,
            request.NameEn,
            request.IsActive);

        await _repository.AddAuditLogAsync(
            DeliveryAuditLog.Create(
                DeliveryAuditAction.TimeWindowUpdated,
                nameof(DeliveryTimeWindow),
                window.DeliveryTimeWindowId,
                userId,
                userEmail,
                AdminDeliveryMapper.Serialize(oldSnapshot),
                AdminDeliveryMapper.Serialize(AdminDeliveryMapper.ToTimeWindowDto(window))),
            ct);

        await _repository.SaveChangesAsync(ct);
        return AdminDeliveryMapper.ToTimeWindowDto(window);
    }

    public async Task DeleteTimeWindowAsync(
        int id,
        string? userId,
        string? userEmail,
        CancellationToken ct = default)
    {
        var window = await _repository.GetTimeWindowByIdAsync(id, ct)
            ?? throw new BusinessException(DeliveryErrors.TimeWindowNotFound);

        var oldSnapshot = AdminDeliveryMapper.ToTimeWindowDto(window);
        await _repository.DeleteTimeWindowAsync(window, ct);

        await _repository.AddAuditLogAsync(
            DeliveryAuditLog.Create(
                DeliveryAuditAction.TimeWindowDeleted,
                nameof(DeliveryTimeWindow),
                id,
                userId,
                userEmail,
                AdminDeliveryMapper.Serialize(oldSnapshot),
                null),
            ct);

        await _repository.SaveChangesAsync(ct);
    }

    public Task<IReadOnlyList<AdminDaySlotDto>> GetSlotsAsync(
        AdminSlotFilterDto filter,
        CancellationToken ct = default) =>
        _repository.GetSlotsAsync(filter, ct);

    public async Task<AdminDaySlotDto> CloseSlotAsync(
        int id,
        string? userId,
        string? userEmail,
        CancellationToken ct = default)
    {
        var slot = await _repository.GetSlotByIdAsync(id, ct)
            ?? throw new BusinessException(DeliveryErrors.SlotNotFound);

        slot.Close();

        await _repository.AddAuditLogAsync(
            DeliveryAuditLog.Create(
                DeliveryAuditAction.SlotClosed,
                nameof(DeliveryDaySlot),
                slot.DeliveryDaySlotId,
                userId,
                userEmail,
                AdminDeliveryMapper.Serialize(new { IsClosed = false }),
                AdminDeliveryMapper.Serialize(new { IsClosed = true, ChangedAt = DateTime.UtcNow })),
            ct);

        await _repository.SaveChangesAsync(ct);

        var isBlackout = await _repository.IsBlackoutDateAsync(slot.DeliveryDate, ct);
        return AdminDeliveryMapper.ToSlotDto(slot, isBlackout);
    }

    public async Task<AdminDaySlotDto> OpenSlotAsync(
        int id,
        string? userId,
        string? userEmail,
        CancellationToken ct = default)
    {
        var slot = await _repository.GetSlotByIdAsync(id, ct)
            ?? throw new BusinessException(DeliveryErrors.SlotNotFound);

        if (await _repository.IsBlackoutDateAsync(slot.DeliveryDate, ct))
            throw new BusinessException(DeliveryErrors.BlackoutDate);

        slot.Reopen();

        await _repository.AddAuditLogAsync(
            DeliveryAuditLog.Create(
                DeliveryAuditAction.SlotOpened,
                nameof(DeliveryDaySlot),
                slot.DeliveryDaySlotId,
                userId,
                userEmail,
                AdminDeliveryMapper.Serialize(new { IsClosed = true }),
                AdminDeliveryMapper.Serialize(new { IsClosed = false, ChangedAt = DateTime.UtcNow })),
            ct);

        await _repository.SaveChangesAsync(ct);
        return AdminDeliveryMapper.ToSlotDto(slot, isBlackout: false);
    }

    public async Task<AdminDaySlotDto> ChangeSlotCapacityAsync(
        int id,
        ChangeSlotCapacityRequestDto request,
        string? userId,
        string? userEmail,
        CancellationToken ct = default)
    {
        var slot = await _repository.GetSlotByIdAsync(id, ct)
            ?? throw new BusinessException(DeliveryErrors.SlotNotFound);

        var oldCapacity = slot.MaxCapacity;

        try
        {
            slot.ChangeMaxCapacity(request.Capacity);
        }
        catch (ArgumentException ex)
        {
            throw new BusinessException(DeliveryErrors.InvalidCapacity, ex.Message);
        }

        await _repository.AddAuditLogAsync(
            DeliveryAuditLog.Create(
                DeliveryAuditAction.SlotCapacityChanged,
                nameof(DeliveryDaySlot),
                slot.DeliveryDaySlotId,
                userId,
                userEmail,
                AdminDeliveryMapper.Serialize(new { Capacity = oldCapacity }),
                AdminDeliveryMapper.Serialize(new { Capacity = slot.MaxCapacity })),
            ct);

        await _repository.SaveChangesAsync(ct);

        var isBlackout = await _repository.IsBlackoutDateAsync(slot.DeliveryDate, ct);
        return AdminDeliveryMapper.ToSlotDto(slot, isBlackout);
    }

    public Task<IReadOnlyList<AdminBlackoutDateDto>> GetBlackoutDatesAsync(CancellationToken ct = default) =>
        _repository.GetBlackoutDatesAsync(ct);

    public async Task<AdminBlackoutDateDto> CreateBlackoutDateAsync(
        CreateBlackoutDateRequestDto request,
        string? userId,
        string? userEmail,
        CancellationToken ct = default)
    {
        var date = ParseDate(request.Date);
        var blackout = DeliveryBlackoutDate.Create(
            date,
            request.Title,
            request.Description,
            request.IsRecurringYearly);

        await _repository.AddBlackoutAsync(blackout, ct);
        await _repository.CloseSlotsForBlackoutAsync(blackout, ct);

        await _repository.AddAuditLogAsync(
            DeliveryAuditLog.Create(
                DeliveryAuditAction.BlackoutCreated,
                nameof(DeliveryBlackoutDate),
                blackout.DeliveryBlackoutDateId,
                userId,
                userEmail,
                null,
                AdminDeliveryMapper.Serialize(AdminDeliveryMapper.ToBlackoutDto(blackout))),
            ct);

        await _repository.SaveChangesAsync(ct);
        return AdminDeliveryMapper.ToBlackoutDto(blackout);
    }

    public async Task<AdminBlackoutDateDto> UpdateBlackoutDateAsync(
        int id,
        UpdateBlackoutDateRequestDto request,
        string? userId,
        string? userEmail,
        CancellationToken ct = default)
    {
        var blackout = await _repository.GetBlackoutByIdAsync(id, ct)
            ?? throw new BusinessException(DeliveryErrors.BlackoutNotFound);

        var oldSnapshot = AdminDeliveryMapper.ToBlackoutDto(blackout);
        var date = ParseDate(request.Date);

        blackout.Update(date, request.Title, request.Description, request.IsRecurringYearly);
        await _repository.CloseSlotsForBlackoutAsync(blackout, ct);

        await _repository.AddAuditLogAsync(
            DeliveryAuditLog.Create(
                DeliveryAuditAction.BlackoutUpdated,
                nameof(DeliveryBlackoutDate),
                blackout.DeliveryBlackoutDateId,
                userId,
                userEmail,
                AdminDeliveryMapper.Serialize(oldSnapshot),
                AdminDeliveryMapper.Serialize(AdminDeliveryMapper.ToBlackoutDto(blackout))),
            ct);

        await _repository.SaveChangesAsync(ct);
        return AdminDeliveryMapper.ToBlackoutDto(blackout);
    }

    public async Task DeleteBlackoutDateAsync(
        int id,
        string? userId,
        string? userEmail,
        CancellationToken ct = default)
    {
        var blackout = await _repository.GetBlackoutByIdAsync(id, ct)
            ?? throw new BusinessException(DeliveryErrors.BlackoutNotFound);

        var oldSnapshot = AdminDeliveryMapper.ToBlackoutDto(blackout);
        await _repository.DeleteBlackoutAsync(blackout, ct);

        await _repository.AddAuditLogAsync(
            DeliveryAuditLog.Create(
                DeliveryAuditAction.BlackoutDeleted,
                nameof(DeliveryBlackoutDate),
                id,
                userId,
                userEmail,
                AdminDeliveryMapper.Serialize(oldSnapshot),
                null),
            ct);

        await _repository.SaveChangesAsync(ct);
    }

    public Task<IReadOnlyList<AdminReservationDto>> GetReservationsAsync(
        AdminReservationFilterDto filter,
        CancellationToken ct = default) =>
        _repository.GetReservationsAsync(filter, ct);

    private static void ValidatePolicyRequest(UpdateDeliveryPolicyRequestDto request)
    {
        if (request.MinLeadTimeDays < 0)
            throw new BusinessException(DeliveryErrors.InvalidSchedule, "MinLeadTimeDays must be >= 0.");

        if (request.MaxPlanningHorizonDays <= request.MinLeadTimeDays)
            throw new BusinessException(
                DeliveryErrors.InvalidSchedule,
                "MaxPlanningHorizonDays must be greater than MinLeadTimeDays.");

        if (request.DefaultIntervalDays <= 0)
            throw new BusinessException(DeliveryErrors.InvalidSchedule, "DefaultIntervalDays must be > 0.");

        if (request.DefaultPreviewSlotCount <= 0)
            throw new BusinessException(DeliveryErrors.InvalidSchedule, "DefaultPreviewSlotCount must be > 0.");

        if (request.ReservationHoldMinutes <= 0)
            throw new BusinessException(DeliveryErrors.InvalidSchedule, "ReservationHoldMinutes must be > 0.");
    }

    private static void ValidateTimeWindowRequest(CreateTimeWindowRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new BusinessException(DeliveryErrors.InvalidSchedule, "Name is required.");

        if (request.Capacity <= 0)
            throw new BusinessException(DeliveryErrors.InvalidCapacity);

        var start = ParseTime(request.StartTime);
        var end = ParseTime(request.EndTime);

        if (end <= start)
            throw new BusinessException(DeliveryErrors.InvalidSchedule, "StartTime must be before EndTime.");
    }

    private static TimeOnly ParseTime(string value) =>
        TimeOnly.Parse(value, CultureInfo.InvariantCulture);

    private static DateOnly ParseDate(string value) =>
        DateOnly.Parse(value, CultureInfo.InvariantCulture);
}
