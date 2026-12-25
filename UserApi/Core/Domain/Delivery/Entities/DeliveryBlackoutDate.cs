namespace UserApi.Core.Domain.Delivery.Entities;

public class DeliveryBlackoutDate
{
    public int DeliveryBlackoutDateId { get; private set; }
    public DateOnly Date { get; private set; }
    public string Title { get; private set; } = null!;
    public string? Description { get; private set; }
    public bool IsRecurringYearly { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    private DeliveryBlackoutDate() { }

    public static DeliveryBlackoutDate Create(
        DateOnly date,
        string title,
        string? description,
        bool isRecurringYearly)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required.");

        return new DeliveryBlackoutDate
        {
            Date = date,
            Title = title.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            IsRecurringYearly = isRecurringYearly,
        };
    }

    public void Update(DateOnly date, string title, string? description, bool isRecurringYearly)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required.");

        Date = date;
        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        IsRecurringYearly = isRecurringYearly;
    }

    public bool Matches(DateOnly targetDate) =>
        IsRecurringYearly
            ? Date.Month == targetDate.Month && Date.Day == targetDate.Day
            : Date == targetDate;
}
