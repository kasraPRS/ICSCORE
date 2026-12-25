namespace UserApi.Core.Errors;

public static class FulfillmentErrors
{
    public static readonly ErrorDefinition StateSyncFailed =
        new(
            "FULFILLMENT_STATE_SYNC_FAILED",
            "بروزرسانی وضعیت سفارش از فولفیل ناموفق بود."
        );

    public static readonly ErrorDefinition ProductNotSynced =
        new(
            "FULFILLMENT_PRODUCT_NOT_SYNCED",
            "محصول هنوز با فولفیل همگام نشده است."
        );

    public static readonly ErrorDefinition InvalidTrackingCode =
        new(
            "FULFILLMENT_INVALID_TRACKING_CODE",
            "کد رهگیری فولفیل معتبر نیست."
        );

    public static readonly ErrorDefinition ProductSyncFailed =
    new(
        "FULFILLMENT_PRODUCT_SYNC_FAILED",
        "همگام‌سازی محصول با فولفیل ناموفق بود."
    );
}