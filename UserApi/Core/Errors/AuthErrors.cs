namespace UserApi.Core.Errors;

public static class AuthErrors
{
    public static readonly ErrorDefinition InvalidToken =
        new(
            "INVALID_TOKEN",
            "توکن معتبر نیست."
        );

    public static readonly ErrorDefinition AccessDenied =
        new(
            "ACCESS_DENIED",
            "دسترسی غیرمجاز."
        );

    public static readonly ErrorDefinition UserNotFound =
        new(
            "USER_NOT_FOUND",
            "کاربر یافت نشد."
        );

    public static readonly ErrorDefinition InvalidCredentials =
        new(
            "INVALID_CREDENTIALS",
            "نام کاربری یا رمز عبور اشتباه است."
        );

    public static readonly ErrorDefinition RefreshTokenInvalid =
        new(
            "AUTH_REFRESH_TOKEN_INVALID",
            "توکن نوسازی معتبر نیست."
        );

    public static readonly ErrorDefinition RefreshTokenExpired =
        new(
            "AUTH_REFRESH_TOKEN_EXPIRED",
            "توکن نوسازی منقضی شده است."
        );

    public static readonly ErrorDefinition RefreshTokenReuseDetected =
        new(
            "AUTH_REFRESH_TOKEN_REUSE_DETECTED",
            "استفاده مجدد از توکن نوسازی شناسایی شد و نشست‌های مرتبط لغو شدند."
        );

    public static readonly ErrorDefinition SessionNotFound =
        new(
            "AUTH_SESSION_NOT_FOUND",
            "نشست یافت نشد."
        );
}
