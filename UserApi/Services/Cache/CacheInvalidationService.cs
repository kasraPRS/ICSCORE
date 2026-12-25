using Microsoft.EntityFrameworkCore;
using UserApi.Data;

namespace UserApi.Services.Cache;

public sealed class CacheInvalidationService(ICacheService cache, ApiDbContext db)
{
    private static string NewVersion() => Guid.NewGuid().ToString("N");

    public async Task<string> GetVersionAsync(string versionKey, CancellationToken ct = default)
    {
        var version = await cache.GetAsync<string>(versionKey, ct);
        if (!string.IsNullOrWhiteSpace(version)) return version;

        version = NewVersion();
        await cache.SetAsync(versionKey, version, TimeSpan.FromDays(365), ct);
        return version;
    }

    private Task RotateVersionAsync(string versionKey, CancellationToken ct) =>
        cache.SetAsync(versionKey, NewVersion(), TimeSpan.FromDays(365), ct);

    public async Task InvalidateProductAsync(int productId, CancellationToken ct = default)
    {
        await cache.RemoveAsync(CacheKeys.Product(productId), ct);
        await RotateVersionAsync(CacheKeys.ProductsListVersion, ct);
        await RotateVersionAsync(CacheKeys.HomeSummaryVersion, ct);
        await RotateVersionAsync(CacheKeys.ActiveOffersVersion, ct);
        await RotateVersionAsync(CacheKeys.BasketsListVersion, ct);

        var basketIds = await db.shoppingBasketItems.AsNoTracking()
            .Where(x => x.ProductId == productId)
            .Select(x => x.ShoppingBasketId)
            .Distinct()
            .ToListAsync(ct);
        foreach (var basketId in basketIds)
            await cache.RemoveAsync(CacheKeys.Basket(basketId), ct);
    }

    public async Task InvalidateCategoryAsync(CancellationToken ct = default)
    {
        await RotateVersionAsync(CacheKeys.CategoryTreeVersion, ct);
        await RotateVersionAsync(CacheKeys.ProductsListVersion, ct);
        await RotateVersionAsync(CacheKeys.AdminCatalogLookupsVersion, ct);
    }

    public async Task InvalidateBasketAsync(int basketId, CancellationToken ct = default)
    {
        await cache.RemoveAsync(CacheKeys.Basket(basketId), ct);
        await RotateVersionAsync(CacheKeys.BasketsListVersion, ct);
        await RotateVersionAsync(CacheKeys.HomeSummaryVersion, ct);
    }

    public Task InvalidateBasketListsAsync(CancellationToken ct = default) =>
        RotateVersionAsync(CacheKeys.BasketsListVersion, ct);

    public Task InvalidateProductListsAsync(CancellationToken ct = default) =>
        RotateVersionAsync(CacheKeys.ProductsListVersion, ct);

    public async Task InvalidateOfferAsync(int offerId, CancellationToken ct = default)
    {
        await cache.RemoveAsync(CacheKeys.Offer(offerId), ct);
        await RotateVersionAsync(CacheKeys.ActiveOffersVersion, ct);
        await RotateVersionAsync(CacheKeys.HomeSummaryVersion, ct);
    }

    public Task InvalidateAdminCatalogAsync(CancellationToken ct = default) =>
        RotateVersionAsync(CacheKeys.AdminCatalogLookupsVersion, ct);

    public Task InvalidateHomeAsync(CancellationToken ct = default) =>
        RotateVersionAsync(CacheKeys.HomeSummaryVersion, ct);

    public Task InvalidateServiceAreasAsync(CancellationToken ct = default) =>
        RotateVersionAsync(CacheKeys.ServiceAreaLookupVersion, ct);
}
