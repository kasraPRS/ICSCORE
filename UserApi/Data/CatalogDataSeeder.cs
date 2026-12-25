using Microsoft.EntityFrameworkCore;
using UserApi.Core.Models;
using UserApi.Services.Cache;

namespace UserApi.Data;

public static class CatalogDataSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;

        var config = sp.GetRequiredService<IConfiguration>();
        if (!config.GetValue("CatalogSeed:SeedMissingProductPrices", false))
            return;

        var db = sp.GetRequiredService<ApiDbContext>();
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("CatalogDataSeeder");
        var defaultPrice = config.GetValue("CatalogSeed:DefaultProductPriceIRR", 2_000_000L);
        var seedDemoProduct = config.GetValue("CatalogSeed:SeedDemoProduct", false);

        if (defaultPrice <= 0)
            return;

        var priceList = await db.PriceLists
            .FirstOrDefaultAsync(x => x.Name == "Regular" && x.IsActive);

        priceList ??= await db.PriceLists.FirstOrDefaultAsync(x => x.IsActive);

        if (priceList is null)
        {
            priceList = new PriceList
            {
                Name = "Regular",
                Currency = "IRR",
                IsActive = true
            };
            db.PriceLists.Add(priceList);
            await db.SaveChangesAsync();
            logger.LogInformation("Created default price list: Regular");
        }

        if (seedDemoProduct)
        {
            await SeedDemoProductAsync(db, priceList, defaultPrice, logger);
            await sp.GetRequiredService<CacheInvalidationService>().InvalidateProductListsAsync();
        }

        var pricedProductIds = await db.ProductPrices
            .Where(x => x.PriceListId == priceList.PriceListId && x.ValidTo == null)
            .Select(x => x.ProductId)
            .Distinct()
            .ToListAsync();

        var missingProductIds = await db.Products
            .Where(x => x.IsActive && !pricedProductIds.Contains(x.ProductId))
            .Select(x => x.ProductId)
            .ToListAsync();

        if (missingProductIds.Count == 0)
            return;

        foreach (var productId in missingProductIds)
        {
            db.ProductPrices.Add(new ProductPrice
            {
                ProductId = productId,
                PriceListId = priceList.PriceListId,
                PriceIRR = defaultPrice,
                ValidFrom = DateTime.UtcNow,
                ValidTo = null
            });
        }

        await db.SaveChangesAsync();
        logger.LogInformation(
            "Seeded default prices for {Count} products at {PriceIRR} IRR",
            missingProductIds.Count,
            defaultPrice);
    }

    private static async Task SeedDemoProductAsync(
        ApiDbContext db,
        PriceList priceList,
        long defaultPrice,
        ILogger logger)
    {
        const string demoSku = "ICSCORE-DEMO-COFFEE-001";

        if (await db.Products.AnyAsync(x => x.SKU == demoSku))
            return;

        var category = await db.Categories.FirstOrDefaultAsync(x => x.Name == "Demo catalog");
        if (category is null)
        {
            category = new Category
            {
                Name = "Demo catalog",
                Name_fa = "کاتالوگ نمونه",
                Description = "Local development demo catalog"
            };
            db.Categories.Add(category);
        }

        var unit = await db.Units.FirstOrDefaultAsync(x => x.Name == "piece");
        if (unit is null)
        {
            unit = new Unit
            {
                Name = "piece",
                Name_fa = "عدد",
                Symbol = "pcs"
            };
            db.Units.Add(unit);
        }

        await db.SaveChangesAsync();

        var product = new Product
        {
            SKU = demoSku,
            NameFa = "قهوهٔ نمونهٔ ICSCORE",
            NameEn = "ICSCORE Demo Coffee",
            Description = "A local-only product for verifying the storefront flow.",
            CategoryId = category.CategoryId,
            UnitId = unit.UnitId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        db.Products.Add(product);
        await db.SaveChangesAsync();

        db.ProductPrices.Add(new ProductPrice
        {
            ProductId = product.ProductId,
            PriceListId = priceList.PriceListId,
            PriceIRR = defaultPrice,
            ValidFrom = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        logger.LogInformation("Seeded local storefront demo product {Sku}", demoSku);
    }
}
