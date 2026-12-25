namespace UserApi.Core.Models.Payments;

public enum PaymentIntentStatus
{
    Pending = 1,
    Processing = 2,
    Succeeded = 3,
    Failed = 4,
    Cancelled = 5
}

public sealed class PaymentIntent
{
    public Guid PaymentIntentId { get; set; } = Guid.NewGuid();
    public int OrderId { get; set; }
    public string UserId { get; set; } = "";
    public string Method { get; set; } = "Wallet";
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "IRR";
    public PaymentIntentStatus Status { get; set; } = PaymentIntentStatus.Pending;
    public string IdempotencyKey { get; set; } = "";
    public string? CorrelationId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime? FailedAtUtc { get; set; }
    public string? FailureCode { get; set; }
    public uint Version { get; set; }

    public CustomerOrder Order { get; set; } = null!;
    public ICollection<PaymentAttempt> Attempts { get; set; } = new List<PaymentAttempt>();
    public PaymentTransaction? Transaction { get; set; }
}
