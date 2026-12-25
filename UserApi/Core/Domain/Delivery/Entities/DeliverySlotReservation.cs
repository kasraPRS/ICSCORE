using UserApi.Core.Domain.Delivery.Enums;

namespace UserApi.Core.Domain.Delivery.Entities;

/// <summary>
/// Capacity reservation for a delivery day slot.
/// Supports temporary holds during checkout and confirmed reservations on order submission.
/// </summary>
public class DeliverySlotReservation
{
    public int DeliverySlotReservationId { get; private set; }
    public int DeliveryDaySlotId { get; private set; }
    public int? CustomerOrderId { get; private set; }
    public int? OrderDeliveryScheduleItemId { get; private set; }
    public DeliverySlotReservationStatus Status { get; private set; } = DeliverySlotReservationStatus.Held;
    public DateTime? HoldExpiresAt { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public DateTime? ConfirmedAt { get; private set; }
    public DateTime? ReleasedAt { get; private set; }

    public DeliveryDaySlot DeliveryDaySlot { get; private set; } = null!;

    private DeliverySlotReservation() { }

    internal static DeliverySlotReservation Create(
        int deliveryDaySlotId,
        int? customerOrderId,
        int? orderDeliveryScheduleItemId,
        DateTime? holdExpiresAt)
    {
        return new DeliverySlotReservation
        {
            DeliveryDaySlotId = deliveryDaySlotId,
            CustomerOrderId = customerOrderId,
            OrderDeliveryScheduleItemId = orderDeliveryScheduleItemId,
            HoldExpiresAt = holdExpiresAt,
            Status = DeliverySlotReservationStatus.Held,
        };
    }

    public bool IsExpired(DateTime utcNow) =>
        Status == DeliverySlotReservationStatus.Held
        && HoldExpiresAt.HasValue
        && HoldExpiresAt.Value <= utcNow;

    public void Confirm(int customerOrderId, int orderDeliveryScheduleItemId)
    {
        CustomerOrderId = customerOrderId;
        OrderDeliveryScheduleItemId = orderDeliveryScheduleItemId;
        Status = DeliverySlotReservationStatus.Confirmed;
        HoldExpiresAt = null;
        ConfirmedAt = DateTime.UtcNow;
    }

    public void Release()
    {
        Status = DeliverySlotReservationStatus.Released;
        ReleasedAt = DateTime.UtcNow;
    }

    public void Expire()
    {
        Status = DeliverySlotReservationStatus.Expired;
        ReleasedAt = DateTime.UtcNow;
    }
}
