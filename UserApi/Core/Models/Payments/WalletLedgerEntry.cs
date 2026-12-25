namespace UserApi.Core.Models.Payments;

public enum WalletLedgerDirection
{
    Debit = 1,
    Credit = 2
}

public sealed class WalletLedgerEntry
{
    public long WalletLedgerEntryId { get; set; }
    public string WalletId { get; set; } = "";
    public string UserId { get; set; } = "";
    public Guid? PaymentTransactionId { get; set; }
    public long? OrderRefundId { get; set; }
    public WalletLedgerDirection Direction { get; set; }
    public decimal Amount { get; set; }
    public decimal BalanceAfter { get; set; }
    public string Currency { get; set; } = "IRR";
    public string EntryType { get; set; } = "";
    public string ReferenceType { get; set; } = "";
    public string ReferenceId { get; set; } = "";
    public string IdempotencyKey { get; set; } = "";
    public string? CorrelationId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Wallet Wallet { get; set; } = null!;
    public PaymentTransaction? PaymentTransaction { get; set; }
    public Orders.OrderRefund? OrderRefund { get; set; }
}
