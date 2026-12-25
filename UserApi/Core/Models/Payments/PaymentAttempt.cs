namespace UserApi.Core.Models.Payments;

public enum PaymentAttemptStatus
{
    Initiated = 1,
    Processing = 2,
    Verified = 3,
    Failed = 4
}

public sealed class PaymentAttempt
{
    public Guid PaymentAttemptId { get; set; } = Guid.NewGuid();
    public Guid PaymentIntentId { get; set; }
    public int AttemptNumber { get; set; }
    public string Provider { get; set; } = "InternalWallet";
    public string ProviderAttemptReference { get; set; } = "";
    public PaymentAttemptStatus Status { get; set; } = PaymentAttemptStatus.Initiated;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "IRR";
    public string IdempotencyKey { get; set; } = "";
    public string? CorrelationId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? VerifiedAtUtc { get; set; }
    public DateTime? FailedAtUtc { get; set; }
    public string? FailureCode { get; set; }
    public uint Version { get; set; }

    public PaymentIntent PaymentIntent { get; set; } = null!;
    public PaymentTransaction? Transaction { get; set; }
}
