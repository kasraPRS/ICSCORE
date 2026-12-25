namespace UserApi.Core.Errors;

public static class UnitErrors
{
    public static readonly ErrorDefinition NameRequired =
        new("UNIT_NAME_REQUIRED", "نام واحد الزامی است.");

    public static readonly ErrorDefinition AlreadyExists =
        new("UNIT_ALREADY_EXISTS", "این واحد قبلاً ثبت شده است.");

    public static readonly ErrorDefinition NotFound =
        new("UNIT_NOT_FOUND", "واحد یافت نشد.");

    public static readonly ErrorDefinition InUse =
        new("UNIT_IN_USE", "این واحد توسط کالاها استفاده شده است و قابل حذف نیست.");
}