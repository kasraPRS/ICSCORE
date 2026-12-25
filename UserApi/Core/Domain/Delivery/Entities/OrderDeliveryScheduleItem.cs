using UserApi.Core.Domain.Delivery.ValueObjects;

namespace UserApi.Core.Domain.Delivery.Entities;

/// <summary>
/// A single delivery occurrence within an order's delivery schedule.
/// </summary>
public class OrderDeliveryScheduleItem
{
    public int OrderDeliveryScheduleItemId { get; private set; }
    public int OrderDeliveryScheduleId { get; private set; }
    public int DeliveryDaySlotId { get; private set; }
    public int? DeliverySlotReservationId { get; private set; }
    public DateOnly DeliveryDate { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public int SequenceNumber { get; private set; }

    public OrderDeliverySchedule OrderDeliverySchedule { get; private set; } = null!;
    public DeliveryDaySlot DeliveryDaySlot { get; private set; } = null!;
    public DeliverySlotReservation? DeliverySlotReservation { get; private set; }

    public DeliverySlotIdentity Identity => new(DeliveryDate, StartTime);

    private OrderDeliveryScheduleItem() { }

    internal static OrderDeliveryScheduleItem Create(
        DeliveryDaySlot slot,
        int sequenceNumber,
        DeliverySlotReservation reservation)
    {
        return new OrderDeliveryScheduleItem
        {
            DeliveryDaySlotId = slot.DeliveryDaySlotId,
            DeliverySlotReservationId = reservation.DeliverySlotReservationId,
            DeliveryDate = slot.DeliveryDate,
            StartTime = slot.StartTime,
            EndTime = slot.EndTime,
            SequenceNumber = sequenceNumber,
            DeliveryDaySlot = slot,
            DeliverySlotReservation = reservation,
        };
    }

    internal void ConfirmReservation(int customerOrderId)
    {
        if (DeliverySlotReservation is null)
        {
            return;
        }

        DeliverySlotReservation.Confirm(customerOrderId, OrderDeliveryScheduleItemId);
    }

    internal void ReleaseReservation()
    {
        if (DeliverySlotReservation is null)
        {
            return;
        }

        DeliveryDaySlot.ReleaseReservation(DeliverySlotReservation);
    }
}
