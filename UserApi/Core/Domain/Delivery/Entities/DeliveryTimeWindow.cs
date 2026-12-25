namespace UserApi.Core.Domain.Delivery.Entities;

/// <summary>
/// Admin-defined delivery time window (e.g. 08:00–10:00).
/// Used to generate available slots per day.
/// </summary>
public class DeliveryTimeWindow
{
    public int DeliveryTimeWindowId { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public string LabelFa { get; private set; } = null!;
    public string? LabelEn { get; private set; }
    public int DefaultMaxCapacity { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    private DeliveryTimeWindow() { }

    public static DeliveryTimeWindow Create(
        TimeOnly startTime,
        TimeOnly endTime,
        string labelFa,
        int defaultMaxCapacity,
        int sortOrder,
        string? labelEn = null)
    {
        if (endTime <= startTime)
        {
            throw new ArgumentException("End time must be after start time.");
        }

        if (defaultMaxCapacity <= 0)
        {
            throw new ArgumentException("Default max capacity must be greater than zero.");
        }

        return new DeliveryTimeWindow
        {
            StartTime = startTime,
            EndTime = endTime,
            LabelFa = labelFa,
            LabelEn = labelEn,
            DefaultMaxCapacity = defaultMaxCapacity,
            SortOrder = sortOrder,
        };
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    public void Update(
        TimeOnly startTime,
        TimeOnly endTime,
        string labelFa,
        int defaultMaxCapacity,
        int sortOrder,
        string? labelEn,
        bool isActive)
    {
        if (endTime <= startTime)
            throw new ArgumentException("End time must be after start time.");

        if (defaultMaxCapacity <= 0)
            throw new ArgumentException("Capacity must be greater than zero.");

        if (string.IsNullOrWhiteSpace(labelFa))
            throw new ArgumentException("Name is required.");

        StartTime = startTime;
        EndTime = endTime;
        LabelFa = labelFa.Trim();
        LabelEn = string.IsNullOrWhiteSpace(labelEn) ? null : labelEn.Trim();
        DefaultMaxCapacity = defaultMaxCapacity;
        SortOrder = sortOrder;
        IsActive = isActive;
    }
}
