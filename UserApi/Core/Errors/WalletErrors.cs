namespace UserApi.Core.Errors;

public static class WalletErrors
{
    public static readonly ErrorDefinition NotFound =
        new(
            "WALLET_NOT_FOUND",
            "کیف پول کاربر یافت نشد."
        );

    public static readonly ErrorDefinition InsufficientBalance =
        new(
            "INSUFFICIENT_BALANCE",
            "موجودی کیف پول کافی نیست."
        );

    public static readonly ErrorDefinition InvalidTransaction =
        new(
            "INVALID_TRANSACTION",
            "تراکنش معتبر نیست."
        );
}