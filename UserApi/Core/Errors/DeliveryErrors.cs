namespace UserApi.Core.Errors;

public static class DeliveryErrors
{
    public static readonly ErrorDefinition SlotNotAvailable =
        new(
            "DELIVERY_SLOT_NOT_AVAILABLE",
            "بازه تحویل انتخاب‌شده در دسترس نیست."
        );

    public static readonly ErrorDefinition SlotOverbooked =
        new(
            "DELIVERY_SLOT_OVERBOOKED",
            "ظرفیت بازه تحویل تکمیل شده است."
        );

    public static readonly ErrorDefinition InvalidSchedule =
        new(
            "DELIVERY_INVALID_SCHEDULE",
            "برنامه تحویل نامعتبر است."
        );

    public static readonly ErrorDefinition ReservationExpired =
        new(
            "DELIVERY_RESERVATION_EXPIRED",
            "رزرو بازه تحویل منقضی شده است."
        );

    public static readonly ErrorDefinition ReservationNotFound =
        new(
            "DELIVERY_RESERVATION_NOT_FOUND",
            "رزرو بازه تحویل یافت نشد."
        );

    public static readonly ErrorDefinition DateOutOfPlanningWindow =
        new(
            "DELIVERY_DATE_OUT_OF_WINDOW",
            "تاریخ تحویل خارج از بازه برنامه‌ریزی مجاز است."
        );

    public static readonly ErrorDefinition NoSlotsSelected =
        new(
            "DELIVERY_NO_SLOTS_SELECTED",
            "حداقل یک بازه تحویل باید انتخاب شود."
        );

    public static readonly ErrorDefinition BlackoutDate =
        new(
            "DELIVERY_BLACKOUT_DATE",
            "تاریخ انتخاب‌شده تعطیل است و امکان رزرو وجود ندارد."
        );

    public static readonly ErrorDefinition PolicyNotFound =
        new(
            "DELIVERY_POLICY_NOT_FOUND",
            "سیاست برنامه‌ریزی تحویل یافت نشد."
        );

    public static readonly ErrorDefinition TimeWindowNotFound =
        new(
            "DELIVERY_TIME_WINDOW_NOT_FOUND",
            "بازه زمانی تحویل یافت نشد."
        );

    public static readonly ErrorDefinition SlotNotFound =
        new(
            "DELIVERY_SLOT_NOT_FOUND",
            "اسلات تحویل یافت نشد."
        );

    public static readonly ErrorDefinition BlackoutNotFound =
        new(
            "DELIVERY_BLACKOUT_NOT_FOUND",
            "روز تعطیل یافت نشد."
        );

    public static readonly ErrorDefinition InvalidCapacity =
        new(
            "DELIVERY_INVALID_CAPACITY",
            "ظرفیت نامعتبر است."
        );
}
