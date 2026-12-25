using UserApi.Core.Models;

namespace UserApi.Core.Models.Orders;

public class OrderStatusHistory
{
    public long OrderStatusHistoryId { get; set; }
    public int OrderId { get; set; }
    public CustomerOrderStatus FromStatus { get; set; }
    public CustomerOrderStatus ToStatus { get; set; }
    public OrderTransitionTrigger Trigger { get; set; }
    public OrderActorType ActorType { get; set; }
    public string? ActorUserId { get; set; }
    public string? Reason { get; set; }
    public int StateVersion { get; set; }
    public bool IsAdministrativeOverride { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? CorrelationId { get; set; }
    public string? ExternalReference { get; set; }
    public string? MetadataJson { get; set; }
    public string? PaymentStatusBefore { get; set; }
    public string? PaymentStatusAfter { get; set; }
    public string? FulfillmentStatusBefore { get; set; }
    public string? FulfillmentStatusAfter { get; set; }
    public string? RefundStatusBefore { get; set; }
    public string? RefundStatusAfter { get; set; }
    public string? IpAddress { get; set; }
    public string? FailureCode { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public CustomerOrder? Order { get; set; }
}
