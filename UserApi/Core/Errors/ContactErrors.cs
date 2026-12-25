namespace UserApi.Core.Errors;

public static class ContactErrors
{
    public static readonly ErrorDefinition NotFound =
        new("CONTACT_NOT_FOUND", "مخاطب یافت نشد.");
}
