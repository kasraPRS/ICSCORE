using System.Security.Cryptography;
using System.Text;

namespace UserApi.Services.Cache;

public static class CacheKeys
{
    public static string Product(int id) => $"catalog:product:public:{id}:v1";
    public const string ProductsListVersion = "catalog:products-list:version:global:v1";
    public static string ProductsList(string version, int? categoryId, int page, int pageSize, string filtersHash) => $"catalog:products-list:public:{version}:{categoryId?.ToString() ?? "all"}:{page}:{pageSize}:{filtersHash}:v1";
    public const string CategoryTreeVersion = "catalog:category-tree:version:global:v1";
    public static string CategoryTree(string version) => $"catalog:category-tree:public:{version}:v1";
    public static string Basket(int id) => $"basket:definition:public:{id}:v1";
    public const string BasketsListVersion = "basket:list:version:global:v1";
    public static string BasketsList(string version, string tier, bool? isQuickExpire, int page, int pageSize, string filtersHash) => $"basket:list:public:{version}:{tier}:{isQuickExpire?.ToString().ToLowerInvariant() ?? "all"}:{page}:{pageSize}:{filtersHash}:v1";
    public static string Offer(int id) => $"catalog:offer:public:{id}:v1";
    public const string ActiveOffersVersion = "catalog:offers:version:global:v1";
    public static string ActiveOffers(string version) => $"catalog:offers:public:{version}:v1";
    public const string AdminCatalogLookupsVersion = "catalog:admin-lookups:version:global:v1";
    public static string AdminCatalogLookups(string version) => $"catalog:admin-lookups:admin:{version}:v1";
    public const string HomeSummaryVersion = "catalog:home-summary:version:global:v1";
    public static string HomeSummary(string version) => $"catalog:home-summary:public:{version}:v1";
    public const string ServiceAreaLookupVersion = "delivery:service-area-lookup:version:global:v1";
    public static string ServiceAreaLookup(string version, string requestHash) => $"delivery:service-area-lookup:public:{version}:{requestHash}:v1";
    public static string UserBasketPreview(string userHash) => $"basket:preview:user:{userHash}:v1";
    public static string UserNotificationsCount(string userHash) => $"notification:unread-count:user:{userHash}:v1";
    public static string HashFilters(params object?[] values)
    {
        var text = string.Join('|', values.Select(x => x?.ToString()?.Trim().ToLowerInvariant() ?? ""));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16].ToLowerInvariant();
    }
}

public static class CacheTtls
{
    public static readonly TimeSpan ProductDetail = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan ProductList = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan CategoryTree = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan ActiveOffers = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan Basket = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan AdminCatalogLookups = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan HomeSummary = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan UserBasketPreview = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan UserNotificationsCount = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan ServiceAreaLookup = TimeSpan.FromSeconds(30);
}
