namespace UserApi.Core.Errors;

public static class CardErrors
{
    public static readonly ErrorDefinition InvalidNumber =
        new("CARD_NUMBER_INVALID", "شماره کارت باید دقیقاً ۱۶ رقم باشد.");

    public static readonly ErrorDefinition InvalidExpirationDate =
        new("CARD_EXPIRATION_INVALID", "تاریخ انقضا باید با قالب MM/YY ارسال شود.");

    public static readonly ErrorDefinition BankPrefixNotFound =
        new("CARD_BANK_PREFIX_NOT_FOUND", "پیش‌شماره کارت معتبر نیست.");

    public static readonly ErrorDefinition AlreadyExists =
        new("CARD_ALREADY_EXISTS", "این کارت قبلاً ثبت شده است.");

    public static readonly ErrorDefinition NotFound =
        new("CARD_NOT_FOUND", "کارت یافت نشد.");
}
