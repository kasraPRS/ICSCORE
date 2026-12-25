using UserApi.Core.Domain.Delivery.Entities;
using UserApi.Core.Models.Orders;

namespace UserApi.Core.Models
{
    public class CustomerOrder
    {
        public int CustomerOrderId { get; set; }
        public string? UserId { get; set; }
        public int? ShoppingBasketId { get; set; }
        public string? ShoppingBasketTitle { get; set; }

        public string ReceiverName { get; set; } = null!;
        public string ReceiverLastName { get; set; } = null!;
        public string ReceiverCellNumber { get; set; } = null!;
        public string ReceiverAddress { get; set; } = null!;
        public string? ReceiverPlate { get; set; }
        public string? ReceiverFloor { get; set; }
        public string? ReceiverUnit { get; set; }
        public string ReceiverZipCode { get; set; } = null!;
        public string GeoNameId { get; set; } = null!;
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public string? WarehouseId { get; set; }
        public bool HasPod { get; set; }

        public CustomerOrderStatus Status { get; set; } = CustomerOrderStatus.Submitted;
        public int StateVersion { get; set; }
        public DateTime? CurrentStateChangedAtUtc { get; set; }
        public DateTime? ExpiresAtUtc { get; set; }
        public DateTime? CancelledAtUtc { get; set; }
        public DateTime? ExpiredAtUtc { get; set; }
        public string? CancellationReason { get; set; }
        public string? ManualReviewReason { get; set; }
        public int FulfillmentRetryCount { get; set; }
        public string? LastFulfillmentFailureCode { get; set; }
        public string? LastFulfillmentFailureReason { get; set; }
        public decimal TotalValue { get; set; }

        public string? FulfillmentTrackingCode { get; set; }
        public string? FulfillmentState { get; set; }
        public string? FulfillmentStatePersian { get; set; }
        public string? Courier { get; set; }
        public string? CourierPersian { get; set; }
        public string? CourierTrackingCode { get; set; }
        public string? FulfillmentLastMessage { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? SentToFulfillmentAt { get; set; }
        public DateTime? LastFulfillmentSyncAt { get; set; }
        public decimal TotalAmount { get; set; }
        public long? PricingQuoteId { get; set; }
        public int? PricingRuleSetId { get; set; }
        public int PricingRuleVersion { get; set; }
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
        public string? AppliedCouponCode { get; set; }
        public DateTime? PricingCalculatedAtUtc { get; set; }
        public DateTime? PricingValidUntilUtc { get; set; }
        public string? PricingConfigurationHash { get; set; }
        public string? PricingResultHash { get; set; }
        public string? PricingBreakdownJson { get; set; }
        public int? ServiceAreaId { get; set; }
        public string? ServiceAreaName { get; set; }
        public int? ServiceAreaGeometryVersion { get; set; }
        public decimal DeliveryFee { get; set; }
        public decimal? ServiceAreaMinimumOrderAmount { get; set; }
        public DateTime? ServiceAreaEvaluatedAt { get; set; }
        public decimal? ServiceAreaEvaluatedLatitude { get; set; }
        public decimal? ServiceAreaEvaluatedLongitude { get; set; }
        public ICollection<CustomerOrderItem> Items { get; set; } = new List<CustomerOrderItem>();
        public string? PaymentTransactionId { get; set; }
        public string PaymentStatus { get; set; } = "Pending";
        public DateTime? PaidAt { get; set; }

        public OrderDeliverySchedule? DeliverySchedule { get; set; }
        public ICollection<OrderStatusHistory> StatusHistory { get; set; } = new List<OrderStatusHistory>();
        public ICollection<OrderRefund> Refunds { get; set; } = new List<OrderRefund>();
    }
}
