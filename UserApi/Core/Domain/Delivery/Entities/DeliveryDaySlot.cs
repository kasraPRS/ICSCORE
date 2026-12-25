using UserApi.Core.Domain.Delivery.Enums;
using UserApi.Core.Domain.Delivery.ValueObjects;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;

namespace UserApi.Core.Domain.Delivery.Entities;

/// <summary>
/// Concrete bookable slot for a specific date and time.
/// Tracks capacity to prevent overbooking.
/// </summary>
public class DeliveryDaySlot
{
    public int DeliveryDaySlotId { get; private set; }
    public DateOnly DeliveryDate { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public int? DeliveryTimeWindowId { get; private set; }
    public int MaxCapacity { get; private set; }
    public int ReservedCount { get; private set; }
    public bool IsClosed { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    public DeliveryTimeWindow? DeliveryTimeWindow { get; private set; }
    public ICollection<DeliverySlotReservation> Reservations { get; private set; } =
        new List<DeliverySlotReservation>();

    public int AvailableCapacity => Math.Max(0, MaxCapacity - ReservedCount);

    public bool HasAvailability => !IsClosed && AvailableCapacity > 0;

    public DeliverySlotIdentity Identity => new(DeliveryDate, StartTime);

    private DeliveryDaySlot() { }

    public static DeliveryDaySlot CreateFromWindow(
        DateOnly deliveryDate,
        DeliveryTimeWindow window)
    {
        return new DeliveryDaySlot
        {
            DeliveryDate = deliveryDate,
            StartTime = window.StartTime,
            EndTime = window.EndTime,
            DeliveryTimeWindowId = window.DeliveryTimeWindowId,
            MaxCapacity = window.DefaultMaxCapacity,
        };
    }

    public static DeliveryDaySlot CreateCustom(
        DateOnly deliveryDate,
        TimeOnly startTime,
        TimeOnly endTime,
        int maxCapacity)
    {
        if (endTime < startTime)
        {
            throw new ArgumentException("End time cannot be before start time.");
        }

        if (maxCapacity <= 0)
        {
            throw new ArgumentException("Max capacity must be greater than zero.");
        }

        return new DeliveryDaySlot
        {
            DeliveryDate = deliveryDate,
            StartTime = startTime,
            EndTime = endTime,
            MaxCapacity = maxCapacity,
        };
    }

    public DeliverySlotReservation Reserve(
        int? customerOrderId,
        int? orderDeliveryScheduleItemId,
        DateTime? holdExpiresAt)
    {
        if (IsClosed)
        {
            throw new BusinessException(DeliveryErrors.SlotNotAvailable);
        }

        if (ReservedCount >= MaxCapacity)
        {
            throw new BusinessException(DeliveryErrors.SlotOverbooked);
        }

        ReservedCount++;

        var reservation = DeliverySlotReservation.Create(
            DeliveryDaySlotId,
            customerOrderId,
            orderDeliveryScheduleItemId,
            holdExpiresAt);

        Reservations.Add(reservation);
        return reservation;
    }

    public void ReleaseReservation(DeliverySlotReservation reservation)
    {
        if (reservation.DeliveryDaySlotId != DeliveryDaySlotId)
        {
            throw new InvalidOperationException("Reservation does not belong to this slot.");
        }

        if (reservation.Status is DeliverySlotReservationStatus.Released
            or DeliverySlotReservationStatus.Expired)
        {
            return;
        }

        reservation.Release();
        ReservedCount = Math.Max(0, ReservedCount - 1);
    }

    public void Close() => IsClosed = true;

    public void Reopen() => IsClosed = false;

    public void ChangeMaxCapacity(int capacity)
    {
        if (capacity <= 0)
            throw new ArgumentException("Capacity must be greater than zero.");

        if (capacity < ReservedCount)
            throw new ArgumentException("Capacity cannot be less than reserved count.");

        MaxCapacity = capacity;
    }
}
