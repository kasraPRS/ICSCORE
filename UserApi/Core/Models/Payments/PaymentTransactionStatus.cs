namespace UserApi.Core.Models.Payments;

public enum PaymentTransactionStatus
{
    Pending = 1,
    Verified = 2,
    Failed = 3,
    PartiallyRefunded = 4,
    Refunded = 5
}
