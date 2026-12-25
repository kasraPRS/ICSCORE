using UserApi.Core.Domain.Delivery.Enums;
using UserApi.Core.Domain.Delivery.ValueObjects;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;

namespace UserApi.Core.Domain.Delivery.Entities;

/// <summary>
/// Aggregate root representing a customer's delivery schedule on an order.
/// Supports recurring (default) and custom multi-slot schedules.
/// </summary>
public class OrderDeliverySchedule
{
    public int OrderDeliveryScheduleId { get; private set; }
    public int CustomerOrderId { get; private set; }
    public DeliveryScheduleMode Mode { get; private set; }
    public DateOnly StartDate { get; private set; }
    public int IntervalDays { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    public ICollection<OrderDeliveryScheduleItem> Items { get; private set; } =
        new List<OrderDeliveryScheduleItem>();

    private OrderDeliverySchedule() { }

    public static OrderDeliverySchedule CreateDefault(
        int customerOrderId,
        DateOnly startDate,
        TimeOnly deliveryTime,
        int intervalDays,
        IReadOnlyList<DeliveryDaySlot> availableSlots,
        DateTime? holdExpiresAt)
    {
        if (intervalDays <= 0)
        {
            throw new BusinessException(DeliveryErrors.InvalidSchedule, "Interval days must be greater than zero.");
        }

        if (availableSlots.Count == 0)
        {
            throw new BusinessException(DeliveryErrors.NoSlotsSelected);
        }

        var schedule = new OrderDeliverySchedule
        {
            CustomerOrderId = customerOrderId,
            Mode = DeliveryScheduleMode.Default,
            StartDate = startDate,
            IntervalDays = intervalDays,
        };

        var sequence = 0;
        foreach (var slot in availableSlots.OrderBy(s => s.DeliveryDate).ThenBy(s => s.StartTime))
        {
            schedule.AddItemFromSlot(slot, customerOrderId, sequence++, holdExpiresAt);
        }

        return schedule;
    }

    public static OrderDeliverySchedule CreateCustom(
        int customerOrderId,
        DateOnly startDate,
        IReadOnlyList<(DeliveryDaySlot Slot, DeliverySlotIdentity Identity)> selectedSlots,
        DateTime? holdExpiresAt)
    {
        if (selectedSlots.Count == 0)
        {
            throw new BusinessException(DeliveryErrors.NoSlotsSelected);
        }

        var schedule = new OrderDeliverySchedule
        {
            CustomerOrderId = customerOrderId,
            Mode = DeliveryScheduleMode.Custom,
            StartDate = startDate,
            IntervalDays = 0,
        };

        var sequence = 0;
        foreach (var (slot, _) in selectedSlots
                     .OrderBy(s => s.Slot.DeliveryDate)
                     .ThenBy(s => s.Slot.StartTime))
        {
            schedule.AddItemFromSlot(slot, customerOrderId, sequence++, holdExpiresAt);
        }

        return schedule;
    }

    public void ConfirmReservations()
    {
        foreach (var item in Items)
        {
            item.ConfirmReservation(CustomerOrderId);
        }
    }

    public void ReleaseAllReservations()
    {
        foreach (var item in Items)
        {
            item.ReleaseReservation();
        }
    }

    private void AddItemFromSlot(
        DeliveryDaySlot slot,
        int customerOrderId,
        int sequenceNumber,
        DateTime? holdExpiresAt)
    {
        var reservation = slot.Reserve(
            customerOrderId,
            orderDeliveryScheduleItemId: null,
            holdExpiresAt);

        var item = OrderDeliveryScheduleItem.Create(
            slot,
            sequenceNumber,
            reservation);

        Items.Add(item);
    }
}
