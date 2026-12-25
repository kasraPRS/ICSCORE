using Microsoft.EntityFrameworkCore;
using UserApi.Data;

namespace UserApi.Helper;

public static class CatalogPriceHelper
{
    public static async Task<int?> ResolveDefaultPriceListIdAsync(
        ApiDbContext db,
        CancellationToken ct = default)
    {
        return await db.PriceLists.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderByDescending(x => x.Name == "Regular")
            .ThenBy(x => x.PriceListId)
            .Select(x => (int?)x.PriceListId)
            .FirstOrDefaultAsync(ct);
    }

    public static async Task<Dictionary<int, long>> GetActivePricesAsync(
        ApiDbContext db,
        IEnumerable<int> productIds,
        int? priceListId,
        CancellationToken ct = default)
    {
        var ids = productIds.Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<int, long>();

        var query = db.ProductPrices.AsNoTracking()
            .Where(x => ids.Contains(x.ProductId) && x.ValidTo == null);

        if (priceListId is not null)
            query = query.Where(x => x.PriceListId == priceListId);

        var prices = await query
            .GroupBy(x => x.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                PriceIRR = g.OrderByDescending(x => x.ValidFrom).First().PriceIRR
            })
            .ToListAsync(ct);

        return prices.ToDictionary(x => x.ProductId, x => x.PriceIRR);
    }
}
