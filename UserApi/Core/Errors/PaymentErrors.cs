namespace UserApi.Core.Errors;

public static class PaymentErrors
{
    public static readonly ErrorDefinition NotFound =
        new("PAYMENT_NOT_FOUND", "پرداخت یافت نشد.");

    public static readonly ErrorDefinition RefundNotFound =
        new("PAYMENT_REFUND_NOT_FOUND", "درخواست بازپرداخت یافت نشد.");

    public static readonly ErrorDefinition RefundStateInvalid =
        new("PAYMENT_REFUND_STATE_INVALID", "وضعیت بازپرداخت برای این عملیات معتبر نیست.");

    public static readonly ErrorDefinition CurrencyMismatch =
        new("PAYMENT_CURRENCY_MISMATCH", "ارز بازپرداخت با پرداخت یکسان نیست.");

    public static readonly ErrorDefinition IdempotencyKeyInvalid =
        new("PAYMENT_IDEMPOTENCY_KEY_INVALID", "کلید Idempotency معتبر نیست.");

    public static readonly ErrorDefinition NotVerified =
        new("PAYMENT_NOT_VERIFIED", "پرداخت هنوز با موفقیت تأیید نشده است.");
}
