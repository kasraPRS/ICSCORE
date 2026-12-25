using System.Globalization;
using System.Text.Json;
using UserApi.Core.Domain.Delivery.Entities;

namespace UserApi.Core.Models.DTOs.Delivery.Admin;

public static class AdminDeliveryMapper
{
    public static AdminDeliveryPolicyDto ToPolicyDto(DeliveryPlanningPolicy policy) =>
        new()
        {
            Id = policy.DeliveryPlanningPolicyId,
            MinLeadTimeDays = policy.MinLeadTimeDays,
            MaxPlanningHorizonDays = policy.MaxPlanningHorizonDays,
            DefaultPreviewSlotCount = policy.DefaultPreviewSlotCount,
            DefaultIntervalDays = policy.DefaultIntervalDays,
            DefaultDeliveryTime = policy.DefaultDeliveryTime.ToString("HH\\:mm", CultureInfo.InvariantCulture),
            ReservationHoldMinutes = policy.ReservationHoldMinutes,
            IsActive = policy.IsActive,
            UpdatedAt = policy.UpdatedAt,
        };

    public static AdminTimeWindowDto ToTimeWindowDto(DeliveryTimeWindow window) =>
        new()
        {
            Id = window.DeliveryTimeWindowId,
            Name = window.LabelFa,
            NameEn = window.LabelEn,
            StartTime = window.StartTime.ToString("HH\\:mm", CultureInfo.InvariantCulture),
            EndTime = window.EndTime.ToString("HH\\:mm", CultureInfo.InvariantCulture),
            Capacity = window.DefaultMaxCapacity,
            DisplayOrder = window.SortOrder,
            IsActive = window.IsActive,
            CreatedAt = window.CreatedAt,
        };

    public static AdminBlackoutDateDto ToBlackoutDto(DeliveryBlackoutDate blackout) =>
        new()
        {
            Id = blackout.DeliveryBlackoutDateId,
            Date = blackout.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Title = blackout.Title,
            Description = blackout.Description,
            IsRecurringYearly = blackout.IsRecurringYearly,
            CreatedAt = blackout.CreatedAt,
        };

    public static AdminDaySlotDto ToSlotDto(DeliveryDaySlot slot, bool isBlackout) =>
        new()
        {
            Id = slot.DeliveryDaySlotId,
            Date = slot.DeliveryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            StartTime = slot.StartTime.ToString("HH\\:mm", CultureInfo.InvariantCulture),
            EndTime = slot.EndTime.ToString("HH\\:mm", CultureInfo.InvariantCulture),
            TimeWindowId = slot.DeliveryTimeWindowId,
            TimeWindowName = slot.DeliveryTimeWindow?.LabelFa,
            MaxCapacity = slot.MaxCapacity,
            ReservedCount = slot.ReservedCount,
            AvailableCapacity = slot.AvailableCapacity,
            IsClosed = slot.IsClosed,
            IsBlackout = isBlackout,
        };

    public static string Serialize(object? value) =>
        value is null ? "" : JsonSerializer.Serialize(value);
}
