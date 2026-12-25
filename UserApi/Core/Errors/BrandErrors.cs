namespace UserApi.Core.Errors;

public static class BrandErrors
{
    public static readonly ErrorDefinition NameRequired =
        new("BRAND_NAME_REQUIRED", "نام برند الزامی است.");

    public static readonly ErrorDefinition AlreadyExists =
        new("BRAND_ALREADY_EXISTS", "این برند قبلاً ثبت شده است.");
    
    public static readonly ErrorDefinition NotFound =
    new("BRAND_NOT_FOUND", "برند یافت نشد.");
}