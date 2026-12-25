using UserApi.Core.Models.Orders;

namespace UserApi.Core.Models.Payments;

public sealed class PaymentTransaction
{
    public Guid PaymentTransactionId { get; set; } = Guid.NewGuid();
    public Guid PaymentIntentId { get; set; }
    public Guid PaymentAttemptId { get; set; }
    public int OrderId { get; set; }
    public string UserId { get; set; } = "";
    public string WalletId { get; set; } = "";
    public string Method { get; set; } = "Wallet";
    public PaymentTransactionStatus Status { get; set; } = PaymentTransactionStatus.Pending;
    public decimal Amount { get; set; }
    public decimal EffectiveRefundAmount { get; set; }
    public decimal RefundedAmount { get; set; }
    public string Currency { get; set; } = "IRR";
    public string IdempotencyKey { get; set; } = "";
    public string ProviderReference { get; set; } = "";
    public string? CorrelationId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? VerifiedAtUtc { get; set; }
    public DateTime? FailedAtUtc { get; set; }
    public string? FailureCode { get; set; }

    public uint Version { get; set; }
    public PaymentIntent PaymentIntent { get; set; } = null!;
    public PaymentAttempt PaymentAttempt { get; set; } = null!;
    public CustomerOrder Order { get; set; } = null!;
    public Wallet Wallet { get; set; } = null!;
    public ICollection<OrderRefund> Refunds { get; set; } = new List<OrderRefund>();
}
