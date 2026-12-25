using UserApi.Core.Models;
using UserApi.Core.Models.DTOs.Delivery;
using UserApi.Core.Models.Inventory;

namespace UserApi.Core.DTOs.Orders;

public class OrderItemDto
{
    public int CustomerOrderItemId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public decimal Count { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalPrice { get; set; }
}

public class OrderResponseDto
{
    public int CustomerOrderId { get; set; }
    public string ReceiverName { get; set; } = "";
    public string ReceiverLastName { get; set; } = "";
    public string ReceiverCellNumber { get; set; } = "";
    public string ReceiverAddress { get; set; } = "";
    public string? ReceiverPlate { get; set; }
    public string? ReceiverFloor { get; set; }
    public string? ReceiverUnit { get; set; }
    public string ReceiverZipCode { get; set; } = "";
    public string GeoNameId { get; set; } = "";
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public bool HasPod { get; set; }
    public decimal TotalAmount { get; set; }
    public long? PricingQuoteId { get; set; }
    public string Currency { get; set; } = "IRR";
    public decimal ItemsGrossAmount { get; set; }
    public decimal ItemDiscountAmount { get; set; }
    public decimal OrderDiscountAmount { get; set; }
    public decimal SubtotalAmount { get; set; }
    public decimal DeliveryDiscountAmount { get; set; }
    public decimal ServiceFee { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal RoundingAdjustment { get; set; }
    public decimal GrandTotal { get; set; }
    public int PricingRuleVersion { get; set; }
    public DateTime? PricingValidUntilUtc { get; set; }
    public int? ServiceAreaId { get; set; }
    public string? ServiceAreaName { get; set; }
    public int? ServiceAreaGeometryVersion { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal? ServiceAreaMinimumOrderAmount { get; set; }
    public DateTime? ServiceAreaEvaluatedAt { get; set; }
    public CustomerOrderStatus Status { get; set; }
    public string PaymentStatus { get; set; } = "";
    public string? PaymentTransactionId { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? FulfillmentTrackingCode { get; set; }
    public string? FulfillmentState { get; set; }
    public string? FulfillmentStatePersian { get; set; }
    public long? InventoryReservationId { get; set; }
    public InventoryReservationStatus? InventoryReservationStatus { get; set; }
    public DateTime? InventoryReservationExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<OrderItemDto> Items { get; set; } = new();
    public DeliveryScheduleDto? DeliverySchedule { get; set; }
    public string? BasketTitle { get; set; }
    public int? BasketCode { get; set; }
}

public class OrderSummaryDto
{
    public int CustomerOrderId { get; set; }
    public decimal TotalAmount { get; set; }
    public long? PricingQuoteId { get; set; }
    public string Currency { get; set; } = "IRR";
    public decimal GrandTotal { get; set; }
    public int? ServiceAreaId { get; set; }
    public string? ServiceAreaName { get; set; }
    public decimal DeliveryFee { get; set; }
    public CustomerOrderStatus Status { get; set; }
    public string PaymentStatus { get; set; } = "";
    public string? FulfillmentTrackingCode { get; set; }
    public string? FulfillmentState { get; set; }
    public string? FulfillmentStatePersian { get; set; }
    public long? InventoryReservationId { get; set; }
    public InventoryReservationStatus? InventoryReservationStatus { get; set; }
    public DateTime? InventoryReservationExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public int ItemCount { get; set; }
    public string ReceiverAddress { get; set; } = "";
    public string? BasketTitle { get; set; }
    public int? BasketCode { get; set; }
    public string ReceiverName { get; set; } = "";
    public string ReceiverCellNumber { get; set; } = "";
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public List<string> DeliveryDates { get; set; } = new();
}

public class AdminOrderSummaryDto : OrderSummaryDto
{
    public string? UserId { get; set; }
    public string ReceiverLastName { get; set; } = "";
}
