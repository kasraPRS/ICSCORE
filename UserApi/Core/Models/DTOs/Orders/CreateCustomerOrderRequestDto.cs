namespace UserApi.Core.DTOs.Orders;

using UserApi.Core.Models.DTOs.Delivery;

public class CreateCustomerOrderRequestDto
{
    public string ReceiverName { get; set; } = "";
    public string ReceiverLastName { get; set; } = "";
    public string ReceiverCellNumber { get; set; } = "";
    public string ReceiverAddress { get; set; } = "";
    public string ReceiverPlate { get; set; } = "";
    public string ReceiverFloor { get; set; } = "";
    public string ReceiverUnit { get; set; } = "";
    public string ReceiverZipCode { get; set; } = "";
    public string GeoNameId { get; set; } = "";
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? WarehouseId { get; set; }
    public bool HasPod { get; set; }
    public int? ShoppingBasketId { get; set; }
    public long? PricingQuoteId { get; set; }
    public string? IdempotencyKey { get; set; }

    public List<CreateCustomerOrderItemDto> Items { get; set; } = new();
    public ValidateDeliveryScheduleRequestDto? DeliverySchedule { get; set; }
}
