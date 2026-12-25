namespace UserApi.Core.Domain.Delivery.Entities;

/// <summary>
/// System-wide delivery planning rules for future scheduling.
/// </summary>
public class DeliveryPlanningPolicy
{
    public int DeliveryPlanningPolicyId { get; private set; }
    public int MinLeadTimeDays { get; private set; }
    public int MaxPlanningHorizonDays { get; private set; }
    public int DefaultPreviewSlotCount { get; private set; }
    public int DefaultIntervalDays { get; private set; }
    public TimeOnly DefaultDeliveryTime { get; private set; }
    public int ReservationHoldMinutes { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime UpdatedAt { get; private set; } = DateTime.UtcNow;

    private DeliveryPlanningPolicy() { }

    public static DeliveryPlanningPolicy CreateDefault()
    {
        return new DeliveryPlanningPolicy
        {
            MinLeadTimeDays = 2,
            MaxPlanningHorizonDays = 90,
            DefaultPreviewSlotCount = 8,
            DefaultIntervalDays = 2,
            DefaultDeliveryTime = new TimeOnly(10, 0),
            ReservationHoldMinutes = 15,
        };
    }

    public bool IsDateWithinPlanningWindow(DateOnly date, DateOnly todayUtc)
    {
        var earliest = todayUtc.AddDays(MinLeadTimeDays);
        var latest = todayUtc.AddDays(MaxPlanningHorizonDays);
        return date >= earliest && date <= latest;
    }

    public IEnumerable<DateOnly> GenerateDefaultDates(DateOnly startDate, int? count = null)
    {
        var slotCount = count ?? DefaultPreviewSlotCount;

        for (var index = 0; index < slotCount; index++)
        {
            yield return startDate.AddDays(index * DefaultIntervalDays);
        }
    }

    public void Update(
        int minLeadTimeDays,
        int maxPlanningHorizonDays,
        int defaultPreviewSlotCount,
        int defaultIntervalDays,
        TimeOnly defaultDeliveryTime,
        int reservationHoldMinutes)
    {
        if (minLeadTimeDays < 0)
            throw new ArgumentException("MinLeadTimeDays must be >= 0.");

        if (maxPlanningHorizonDays <= minLeadTimeDays)
            throw new ArgumentException("MaxPlanningHorizonDays must be greater than MinLeadTimeDays.");

        if (defaultPreviewSlotCount <= 0)
            throw new ArgumentException("DefaultPreviewSlotCount must be > 0.");

        if (defaultIntervalDays <= 0)
            throw new ArgumentException("DefaultIntervalDays must be > 0.");

        if (reservationHoldMinutes <= 0)
            throw new ArgumentException("ReservationHoldMinutes must be > 0.");

        MinLeadTimeDays = minLeadTimeDays;
        MaxPlanningHorizonDays = maxPlanningHorizonDays;
        DefaultPreviewSlotCount = defaultPreviewSlotCount;
        DefaultIntervalDays = defaultIntervalDays;
        DefaultDeliveryTime = defaultDeliveryTime;
        ReservationHoldMinutes = reservationHoldMinutes;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Activate()
    {
        IsActive = true;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Deactivate()
    {
        IsActive = false;
        UpdatedAt = DateTime.UtcNow;
    }
}
