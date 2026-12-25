using System.Globalization;

namespace UserApi.Core.Domain.Delivery.ValueObjects;

public sealed record DeliverySlotIdentity(DateOnly Date, TimeOnly StartTime)
{
    public string ToSlotKey() =>
        $"{Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}-{StartTime.ToString("HH\\:mm", CultureInfo.InvariantCulture)}";

    public static DeliverySlotIdentity Parse(string slotKey)
    {
        var separatorIndex = slotKey.LastIndexOf('-');
        if (separatorIndex <= 0)
        {
            throw new FormatException("Invalid delivery slot key format.");
        }

        var datePart = slotKey[..separatorIndex];
        var timePart = slotKey[(separatorIndex + 1)..];

        return new DeliverySlotIdentity(
            DateOnly.Parse(datePart, CultureInfo.InvariantCulture),
            TimeOnly.Parse(timePart, CultureInfo.InvariantCulture));
    }
}
