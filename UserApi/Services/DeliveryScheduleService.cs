using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UserApi.Core.Domain.Delivery.Entities;
using UserApi.Core.Domain.Delivery.Enums;
using UserApi.Core.Domain.Delivery.ValueObjects;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces;
using UserApi.Core.Models.DTOs.Delivery;
using UserApi.Data;

namespace UserApi.Services;

public class DeliveryScheduleService : IDeliveryScheduleService
{
    private readonly IDeliveryScheduleRepository _repository;
    private readonly ApiDbContext _db;

    public DeliveryScheduleService(IDeliveryScheduleRepository repository, ApiDbContext db)
    {
        _repository = repository;
        _db = db;
    }

    public async Task<ServiceResponse<DeliveryPlanningPolicyDto>> GetPolicyAsync(CancellationToken ct = default)
    {
        var policy = await _repository.GetActivePolicyAsync(ct);

        return new ServiceResponse<DeliveryPlanningPolicyDto>
        {
            Success = true,
            Data = MapPolicy(policy),
        };
    }

    public async Task<ServiceResponse<IReadOnlyList<DeliveryDateDto>>> GetAvailableDatesAsync(
        CancellationToken ct = default)
    {
        var policy = await _repository.GetActivePolicyAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = today.AddDays(policy.MinLeadTimeDays);
        var to = today.AddDays(policy.MaxPlanningHorizonDays);

        await _repository.ReleaseExpiredReservationsAsync(ct);
        await _repository.CleanupInvalidDeliverySlotsAsync(ct);
        await _repository.EnsureSlotsForRangeAsync(from, to, ct);

        var dates = await _repository.GetDatesWithAvailabilityAsync(from, to, ct);

        return new ServiceResponse<IReadOnlyList<DeliveryDateDto>>
        {
            Success = true,
            Data = dates
                .Select(x => new DeliveryDateDto
                {
                    Date = x.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    AvailableSlotCount = x.AvailableCount,
                })
                .ToList(),
        };
    }

    public async Task<ServiceResponse<IReadOnlyList<DeliverySlotDto>>> GetAvailableSlotsForDateAsync(
        string date,
        CancellationToken ct = default)
    {
        var deliveryDate = ParseDate(date);
        var policy = await _repository.GetActivePolicyAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        if (!policy.IsDateWithinPlanningWindow(deliveryDate, today))
        {
            return new ServiceResponse<IReadOnlyList<DeliverySlotDto>>
            {
                Success = false,
                Code = DeliveryErrors.DateOutOfPlanningWindow.Code,
                Message = DeliveryErrors.DateOutOfPlanningWindow.Message,
            };
        }

        if (await _repository.IsBlackoutDateAsync(deliveryDate, ct))
        {
            return new ServiceResponse<IReadOnlyList<DeliverySlotDto>>
            {
                Success = true,
                Data = Array.Empty<DeliverySlotDto>(),
            };
        }

        await _repository.ReleaseExpiredReservationsAsync(ct);
        await _repository.EnsureSlotsForRangeAsync(deliveryDate, deliveryDate, ct);

        var slots = await _repository.GetDaySlotsAsync(deliveryDate, ct);

        return new ServiceResponse<IReadOnlyList<DeliverySlotDto>>
        {
            Success = true,
            Data = slots.Select(MapSlot).ToList(),
        };
    }

    public async Task<ServiceResponse<DeliveryScheduleDto>> BuildDefaultPreviewAsync(
        string startDate,
        string? time,
        int? intervalDays,
        int? count,
        CancellationToken ct = default)
    {
        var policy = await _repository.GetActivePolicyAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var parsedStartDate = NormalizeStartDate(ParseDate(startDate), policy, today);
        var deliveryTime = ParseTime(time ?? policy.DefaultDeliveryTime.ToString("HH:mm"));
        var interval = intervalDays ?? policy.DefaultIntervalDays;
        var slotCount = count ?? policy.DefaultPreviewSlotCount;

        var dates = policy.GenerateDefaultDates(parsedStartDate, slotCount).ToList();
        await _repository.EnsureSlotsForRangeAsync(dates.First(), dates.Last(), ct);

        var slots = new List<DeliverySlotDto>();
        foreach (var date in dates)
        {
            var daySlot = await _repository.GetOrCreateSlotForTimeAsync(date, deliveryTime, ct);
            slots.Add(MapSlot(daySlot));
        }

        return new ServiceResponse<DeliveryScheduleDto>
        {
            Success = true,
            Data = new DeliveryScheduleDto
            {
                Mode = "default",
                IntervalDays = interval,
                StartDate = parsedStartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Slots = slots,
            },
        };
    }

    public async Task<ServiceResponse<DeliveryScheduleDto>> ValidateScheduleAsync(
        ValidateDeliveryScheduleRequestDto request,
        CancellationToken ct = default)
    {
        await _repository.ReleaseExpiredReservationsAsync(ct);

        if (request.Mode.Equals("default", StringComparison.OrdinalIgnoreCase))
        {
            return await ValidateDefaultScheduleAsync(request, ct);
        }

        if (request.Mode.Equals("custom", StringComparison.OrdinalIgnoreCase))
        {
            return await ValidateCustomScheduleAsync(request, ct);
        }

        return new ServiceResponse<DeliveryScheduleDto>
        {
            Success = false,
            Code = DeliveryErrors.InvalidSchedule.Code,
            Message = DeliveryErrors.InvalidSchedule.Message,
        };
    }

    public async Task<OrderDeliverySchedule> AttachScheduleToOrderAsync(
        int customerOrderId,
        ValidateDeliveryScheduleRequestDto request,
        CancellationToken ct = default)
    {
        var validation = await ValidateScheduleAsync(request, ct);
        if (!validation.Success || validation.Data is null)
        {
            if (validation.Code == DeliveryErrors.SlotOverbooked.Code)
            {
                throw new BusinessException(
                    DeliveryErrors.SlotOverbooked,
                    validation.Message ?? DeliveryErrors.SlotOverbooked.Message);
            }

            throw new BusinessException(
                DeliveryErrors.InvalidSchedule,
                validation.Message ?? DeliveryErrors.InvalidSchedule.Message);
        }

        var ownsTransaction = _db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await _db.Database.BeginTransactionAsync(ct)
            : null;

        try
        {
            var policy = await _repository.GetActivePolicyAsync(ct);
            var holdExpiresAt = DateTime.UtcNow.AddMinutes(policy.ReservationHoldMinutes);
            var startDate = ParseDate(request.StartDate);

            OrderDeliverySchedule schedule;

            if (request.Mode.Equals("default", StringComparison.OrdinalIgnoreCase))
            {
                var deliveryTime = ParseTime(
                    request.Slots.FirstOrDefault()?.Time
                    ?? policy.DefaultDeliveryTime.ToString("HH:mm", CultureInfo.InvariantCulture));

                var slots = new List<DeliveryDaySlot>();
                foreach (var slotRequest in request.Slots)
                {
                    var date = ParseDate(slotRequest.Date);
                    var time = ParseTime(slotRequest.Time);
                    var daySlot = await _repository.GetOrCreateSlotForTimeAsync(date, time, ct);
                    slots.Add(daySlot);
                }

                if (slots.Count == 0)
                {
                    var generatedDates = policy
                        .GenerateDefaultDates(startDate, request.Slots.Count > 0 ? request.Slots.Count : null)
                        .ToList();

                    foreach (var date in generatedDates)
                    {
                        slots.Add(await _repository.GetOrCreateSlotForTimeAsync(date, deliveryTime, ct));
                    }
                }

                var lockedSlots = await LockAndValidateCapacityAsync(slots, ct);
                schedule = OrderDeliverySchedule.CreateDefault(
                    customerOrderId,
                    startDate,
                    deliveryTime,
                    request.IntervalDays > 0 ? request.IntervalDays : policy.DefaultIntervalDays,
                    lockedSlots,
                    holdExpiresAt);
            }
            else
            {
                var requestedSlots = new List<(DeliveryDaySlot Slot, DeliverySlotIdentity Identity)>();

                foreach (var slotRequest in request.Slots)
                {
                    var date = ParseDate(slotRequest.Date);
                    var time = ParseTime(slotRequest.Time);
                    var daySlot = await _repository.GetOrCreateSlotForTimeAsync(date, time, ct);
                    requestedSlots.Add((daySlot, new DeliverySlotIdentity(date, time)));
                }

                var lockedSlots = await LockAndValidateCapacityAsync(
                    requestedSlots.Select(x => x.Slot).ToList(),
                    ct);
                var lockedById = lockedSlots.ToDictionary(x => x.DeliveryDaySlotId);
                var selectedSlots = requestedSlots
                    .Select(x => (lockedById[x.Slot.DeliveryDaySlotId], x.Identity))
                    .ToList();

                schedule = OrderDeliverySchedule.CreateCustom(
                    customerOrderId,
                    startDate,
                    selectedSlots,
                    holdExpiresAt);
            }

            await _repository.AddScheduleAsync(schedule, ct);
            schedule.ConfirmReservations();
            await _repository.SaveChangesAsync(ct);

            if (ownsTransaction && transaction is not null)
                await transaction.CommitAsync(ct);

            return schedule;
        }
        catch (PostgresException ex) when (
            ex.SqlState is PostgresErrorCodes.CheckViolation or PostgresErrorCodes.UniqueViolation)
        {
            throw new BusinessException(DeliveryErrors.SlotOverbooked);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.CheckViolation or PostgresErrorCodes.UniqueViolation
            })
        {
            throw new BusinessException(DeliveryErrors.SlotOverbooked);
        }
    }

    private async Task<IReadOnlyList<DeliveryDaySlot>> LockAndValidateCapacityAsync(
        IReadOnlyCollection<DeliveryDaySlot> requestedSlots,
        CancellationToken ct)
    {
        var requestedIds = requestedSlots
            .Select(x => x.DeliveryDaySlotId)
            .ToArray();

        if (requestedIds.Length != requestedIds.Distinct().Count())
            throw new BusinessException(DeliveryErrors.InvalidSchedule, "A delivery slot cannot be selected more than once.");

        var lockedSlots = await _repository.LockDaySlotsAsync(requestedIds, ct);
        if (lockedSlots.Count != requestedIds.Length)
            throw new BusinessException(DeliveryErrors.SlotNotFound);

        if (lockedSlots.Any(x => !x.HasAvailability))
            throw new BusinessException(DeliveryErrors.SlotOverbooked);

        return lockedSlots;
    }

    private async Task<ServiceResponse<DeliveryScheduleDto>> ValidateDefaultScheduleAsync(
        ValidateDeliveryScheduleRequestDto request,
        CancellationToken ct)
    {
        var policy = await _repository.GetActivePolicyAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var startDate = NormalizeStartDate(ParseDate(request.StartDate), policy, today);

        var deliveryTime = ParseTime(
            request.Slots.FirstOrDefault()?.Time
            ?? policy.DefaultDeliveryTime.ToString("HH:mm", CultureInfo.InvariantCulture));

        var interval = request.IntervalDays > 0 ? request.IntervalDays : policy.DefaultIntervalDays;
        var slotCount = request.Slots.Count > 0
            ? request.Slots.Count
            : policy.DefaultPreviewSlotCount;
        var dates = policy.GenerateDefaultDates(startDate, slotCount).ToList();

        if (dates.Count == 0)
        {
            return Fail(DeliveryErrors.NoSlotsSelected);
        }

        await _repository.EnsureSlotsForRangeAsync(dates.First(), dates.Last(), ct);

        var slots = new List<DeliverySlotDto>();
        foreach (var date in dates)
        {
            if (!policy.IsDateWithinPlanningWindow(date, today))
            {
                return Fail(DeliveryErrors.DateOutOfPlanningWindow);
            }

            if (await _repository.IsBlackoutDateAsync(date, ct))
            {
                return Fail(DeliveryErrors.BlackoutDate);
            }

            var daySlot = await _repository.GetOrCreateSlotForTimeAsync(date, deliveryTime, ct);
            if (!daySlot.HasAvailability)
            {
                return Fail(DeliveryErrors.SlotOverbooked);
            }

            slots.Add(MapSlot(daySlot));
        }

        return new ServiceResponse<DeliveryScheduleDto>
        {
            Success = true,
            Data = new DeliveryScheduleDto
            {
                Mode = "default",
                IntervalDays = interval,
                StartDate = startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Slots = slots,
            },
        };
    }

    private async Task<ServiceResponse<DeliveryScheduleDto>> ValidateCustomScheduleAsync(
        ValidateDeliveryScheduleRequestDto request,
        CancellationToken ct)
    {
        if (request.Slots.Count == 0)
        {
            return Fail(DeliveryErrors.NoSlotsSelected);
        }

        var policy = await _repository.GetActivePolicyAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var startDate = NormalizeStartDate(ParseDate(request.StartDate), policy, today);
        var slots = new List<DeliverySlotDto>();

        foreach (var slotRequest in request.Slots)
        {
            var date = ParseDate(slotRequest.Date);
            var time = ParseTime(slotRequest.Time);

            if (!policy.IsDateWithinPlanningWindow(date, today))
            {
                return Fail(DeliveryErrors.DateOutOfPlanningWindow);
            }

            if (await _repository.IsBlackoutDateAsync(date, ct))
            {
                return Fail(DeliveryErrors.BlackoutDate);
            }

            var daySlot = await _repository.GetOrCreateSlotForTimeAsync(date, time, ct);
            if (!daySlot.HasAvailability)
            {
                return Fail(DeliveryErrors.SlotOverbooked);
            }

            slots.Add(MapSlot(daySlot));
        }

        return new ServiceResponse<DeliveryScheduleDto>
        {
            Success = true,
            Data = new DeliveryScheduleDto
            {
                Mode = "custom",
                IntervalDays = 0,
                StartDate = startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Slots = slots.OrderBy(x => x.Date).ThenBy(x => x.Time).ToList(),
            },
        };
    }

    private static DateOnly NormalizeStartDate(
        DateOnly requestedStartDate,
        DeliveryPlanningPolicy policy,
        DateOnly today)
    {
        var earliest = today.AddDays(policy.MinLeadTimeDays);
        var latest = today.AddDays(policy.MaxPlanningHorizonDays);

        if (requestedStartDate < earliest)
        {
            return earliest;
        }

        if (requestedStartDate > latest)
        {
            return latest;
        }

        return requestedStartDate;
    }

    private static ServiceResponse<DeliveryScheduleDto> Fail(ErrorDefinition error) =>
        new()
        {
            Success = false,
            Code = error.Code,
            Message = error.Message,
        };

    private static DeliveryPlanningPolicyDto MapPolicy(DeliveryPlanningPolicy policy) =>
        new()
        {
            MinLeadTimeDays = policy.MinLeadTimeDays,
            MaxPlanningHorizonDays = policy.MaxPlanningHorizonDays,
            DefaultPreviewSlotCount = policy.DefaultPreviewSlotCount,
            DefaultIntervalDays = policy.DefaultIntervalDays,
            DefaultDeliveryTime = policy.DefaultDeliveryTime.ToString("HH:mm", CultureInfo.InvariantCulture),
            ReservationHoldMinutes = policy.ReservationHoldMinutes,
        };

    private static DeliverySlotDto MapSlot(DeliveryDaySlot slot) =>
        new()
        {
            Id = slot.Identity.ToSlotKey(),
            Date = slot.DeliveryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Time = slot.StartTime.ToString("HH\\:mm", CultureInfo.InvariantCulture),
            AvailableCapacity = slot.AvailableCapacity,
            IsAvailable = slot.HasAvailability,
        };

    private static DateOnly ParseDate(string value) =>
        DateOnly.Parse(value, CultureInfo.InvariantCulture);

    private static TimeOnly ParseTime(string value) =>
        TimeOnly.Parse(value, CultureInfo.InvariantCulture);
}
