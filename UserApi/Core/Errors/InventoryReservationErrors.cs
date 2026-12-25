namespace UserApi.Core.Errors;

public static class InventoryReservationErrors
{
    public static readonly ErrorDefinition Disabled =
        new("INVENTORY_RESERVATION_DISABLED", "رزرو موجودی غیرفعال است.");

    public static readonly ErrorDefinition NotFound =
        new("RESERVATION_NOT_FOUND", "رزرو موجودی یافت نشد.");

    public static readonly ErrorDefinition Expired =
        new("RESERVATION_EXPIRED", "رزرو موجودی منقضی شده است.");

    public static readonly ErrorDefinition AlreadyCaptured =
        new("RESERVATION_ALREADY_CAPTURED", "رزرو موجودی قبلاً نهایی شده است.");

    public static readonly ErrorDefinition AlreadyReleased =
        new("RESERVATION_ALREADY_RELEASED", "رزرو موجودی قبلاً آزاد شده است.");

    public static readonly ErrorDefinition InvalidState =
        new("INVALID_RESERVATION_STATE", "وضعیت رزرو موجودی معتبر نیست.");

    public static readonly ErrorDefinition OwnershipMismatch =
        new("RESERVATION_OWNERSHIP_MISMATCH", "رزرو موجودی متعلق به این کاربر نیست.");

    public static readonly ErrorDefinition IdempotencyConflict =
        new("IDEMPOTENCY_CONFLICT", "کلید تکرارپذیری قبلاً برای درخواست متفاوت استفاده شده است.");

    public static readonly ErrorDefinition ConcurrencyConflict =
        new("CONCURRENCY_CONFLICT", "عملیات هم‌زمان دیگری رزرو موجودی را تغییر داده است.");

    public static readonly ErrorDefinition InsufficientStock =
        new("INSUFFICIENT_STOCK", "موجودی کافی برای یک یا چند کالا وجود ندارد.");

    public static readonly ErrorDefinition InvalidQuantity =
        new("INVALID_RESERVATION_QUANTITY", "تعداد رزرو موجودی معتبر نیست.");

    public static readonly ErrorDefinition PaymentNotVerified =
        new("PAYMENT_NOT_VERIFIED", "پرداخت سفارش تأیید نشده است.");
}
