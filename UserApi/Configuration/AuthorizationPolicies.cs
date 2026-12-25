namespace UserApi.Configuration;

public static class AuthorizationPolicies
{
    public const string CatalogRead = "Catalog.Read";
    public const string CatalogManage = "Catalog.Manage";
    public const string PricingManage = "Pricing.Manage";
    public const string InventoryManage = "Inventory.Manage";
    public const string AdminAccess = "Admin.Access";
}
