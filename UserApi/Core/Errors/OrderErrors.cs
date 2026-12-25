namespace UserApi.Core.Errors;

public static class OrderErrors
{
    public static readonly ErrorDefinition NotFound =
        new(
            "ORDER_NOT_FOUND",
            "سفارش یافت نشد."
        );

    public static readonly ErrorDefinition AlreadyPaid =
        new(
            "ORDER_ALREADY_PAID",
            "سفارش قبلاً پرداخت شده است."
        );

    public static readonly ErrorDefinition InvalidAmount =
        new(
            "ORDER_INVALID_AMOUNT",
            "مبلغ سفارش نامعتبر است."
        );

    public static readonly ErrorDefinition PricingSnapshotMissing =
        new(
            "ORDER_PRICING_SNAPSHOT_MISSING",
            "اسنپ‌شات قیمت سفارش موجود نیست."
        );

    public static readonly ErrorDefinition PricingSnapshotInvalid =
        new(
            "ORDER_PRICING_SNAPSHOT_INVALID",
            "اسنپ‌شات قیمت سفارش معتبر نیست."
        );

    public static readonly ErrorDefinition PaymentAmountMismatch =
        new(
            "PAYMENT_AMOUNT_MISMATCH",
            "مبلغ پرداخت با مبلغ قطعی سفارش هم‌خوانی ندارد."
        );

    public static readonly ErrorDefinition PaymentCurrencyMismatch =
        new(
            "PAYMENT_CURRENCY_MISMATCH",
            "واحد پول پرداخت با سفارش هم‌خوانی ندارد."
        );

    public static readonly ErrorDefinition PricingQuoteRequired =
        new(
            "PRICING_QUOTE_REQUIRED",
            "برای ثبت سفارش، Quote معتبر قیمت الزامی است."
        );

    public static readonly ErrorDefinition PricingQuoteExpired =
        new(
            "PRICING_QUOTE_EXPIRED",
            "Quote قیمت منقضی شده است."
        );

    public static readonly ErrorDefinition PricingQuoteBasketChanged =
        new(
            "PRICING_QUOTE_BASKET_CHANGED",
            "سبد یا اطلاعات تحویل بعد از ایجاد Quote تغییر کرده است."
        );

    public static readonly ErrorDefinition PricingQuoteApproximate =
        new(
            "PRICING_QUOTE_APPROXIMATE",
            "Quote تقریبی برای ثبت سفارش قابل استفاده نیست."
        );

    public static readonly ErrorDefinition NoItems =
        new(
            "ORDER_HAS_NO_ITEMS",
            "سفارش هیچ آیتمی ندارد."
        );

    public static readonly ErrorDefinition InvalidState =
        new(
            "ORDER_INVALID_STATE",
            "وضعیت سفارش معتبر نیست."
        );

    public static readonly ErrorDefinition TransitionNotAllowed =
        new("ORDER_TRANSITION_NOT_ALLOWED", "تغییر وضعیت سفارش مجاز نیست.");

    public static readonly ErrorDefinition StateVersionConflict =
        new("ORDER_STATE_VERSION_CONFLICT", "نسخه وضعیت سفارش تغییر کرده است.");

    public static readonly ErrorDefinition ReasonRequired =
        new("ORDER_REASON_REQUIRED", "ثبت دلیل برای این تغییر وضعیت الزامی است.");

    public static readonly ErrorDefinition PaymentNotConfirmed =
        new("ORDER_PAYMENT_NOT_CONFIRMED", "پرداخت سفارش تأیید نشده است.");

    public static readonly ErrorDefinition AlreadyCancelled =
        new("ORDER_ALREADY_CANCELLED", "سفارش قبلاً لغو شده است.");

    public static readonly ErrorDefinition AlreadyExpired =
        new("ORDER_ALREADY_EXPIRED", "سفارش قبلاً منقضی شده است.");

    public static readonly ErrorDefinition NotCancellable =
        new("ORDER_NOT_CANCELLABLE", "این سفارش قابل لغو مستقیم نیست.");

    public static readonly ErrorDefinition RefundAmountInvalid =
        new("ORDER_REFUND_AMOUNT_INVALID", "مبلغ بازگشت وجه معتبر نیست.");

    public static readonly ErrorDefinition RefundExceedsPaidAmount =
        new("ORDER_REFUND_EXCEEDS_PAID_AMOUNT", "مبلغ بازگشت وجه از مبلغ پرداخت‌شده بیشتر است.");

    public static readonly ErrorDefinition FulfillmentRetryNotAllowed =
        new("ORDER_FULFILLMENT_RETRY_NOT_ALLOWED", "تلاش مجدد فولفیلمنت برای این سفارش مجاز نیست.");

    public static readonly ErrorDefinition ManualReviewRequired =
        new("ORDER_MANUAL_REVIEW_REQUIRED", "این تغییر نیازمند بررسی دستی است.");

    public static readonly ErrorDefinition IdempotencyConflict =
        new("ORDER_IDEMPOTENCY_CONFLICT", "کلید idempotency با درخواست متفاوتی استفاده شده است.");

    public static readonly ErrorDefinition ActorNotAllowed =
        new("ORDER_ACTOR_NOT_ALLOWED", "این actor اجازه انجام تغییر وضعیت را ندارد.");

    public static readonly ErrorDefinition ProductNotFound =
        new("PRODUCT_NOT_FOUND", "یک یا چند محصول یافت نشد.");

    public static readonly ErrorDefinition InvalidItemCount =
        new("ORDER_INVALID_ITEM_COUNT", "تعداد آیتم سفارش معتبر نیست.");
    public static readonly ErrorDefinition ProductSyncFailed =
    new(
        "FULFILLMENT_PRODUCT_SYNC_FAILED",
        "همگام‌سازی محصول با فولفیل ناموفق بود."
    );
}
