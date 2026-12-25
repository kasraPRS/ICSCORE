using UserApi.Core.Models;

namespace UserApi.Core.Models.Orders;

public class OrderRefund
{
    public long OrderRefundId { get; set; }
    public int OrderId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "IRR";
    public OrderRefundStatus Status { get; set; } = OrderRefundStatus.Requested;
    public string? Reason { get; set; }
    public string? ActorUserId { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? CompletionIdempotencyKey { get; set; }
    public Guid PaymentTransactionId { get; set; }
    public string? ExternalReference { get; set; }
    public string? FailureCode { get; set; }
    public string? FailureReason { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime? FailedAtUtc { get; set; }

    public CustomerOrder? Order { get; set; }
    public Payments.PaymentTransaction? PaymentTransaction { get; set; }
}
