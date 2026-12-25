namespace UserApi.Core.DTOs.Fulfillment.Responses;

public class OrderStateDto
{
    public string? TrackingCode { get; set; }

    public string? Courier { get; set; }

    public string? CourierPersian { get; set; }

    public string? CourierTrackingCode { get; set; }

    public string? State { get; set; }

    public string? StatePersian { get; set; }
}