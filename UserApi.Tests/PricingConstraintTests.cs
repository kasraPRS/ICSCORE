using Microsoft.EntityFrameworkCore;
using UserApi.Core.Models;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class PricingConstraintTests
{
    private readonly PostgresFixture _fixture;

    public PricingConstraintTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task ConcurrentOverlappingPriceRanges_AllowExactlyOneWriter()
    {
        var (priceListId, productId) = await SeedPriceScopeAsync();
        var validFrom = DateTime.UtcNow.AddMinutes(-1);
        var validTo = validFrom.AddDays(1);

        async Task<bool> InsertAsync(long price)
        {
            await using var db = _fixture.CreateDbContext();
            db.ProductPrices.Add(new ProductPrice
            {
                PriceListId = priceListId,
                ProductId = productId,
                PriceIRR = price,
                ValidFrom = validFrom,
                ValidTo = validTo
            });

            try
            {
                await db.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateException)
            {
                return false;
            }
        }

        var results = await Task.WhenAll(InsertAsync(10_000), InsertAsync(20_000));

        await using var verifyDb = _fixture.CreateDbContext();
        var storedCount = await verifyDb.ProductPrices.CountAsync(
            x => x.PriceListId == priceListId && x.ProductId == productId);
        Assert.Equal(1, results.Count(x => x));
        Assert.Equal(1, storedCount);
    }

    [Fact]
    public async Task PricingCheckConstraints_RejectInvalidDirectSql()
    {
        var (priceListId, productId) = await SeedPriceScopeAsync();
        await using var db = _fixture.CreateDbContext();

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            db.ProductPrices.Add(new ProductPrice
            {
                PriceListId = priceListId,
                ProductId = productId,
                PriceIRR = -1,
                ValidFrom = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });

        db.ChangeTracker.Clear();
        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            var validFrom = DateTime.UtcNow;
            db.ProductPrices.Add(new ProductPrice
            {
                PriceListId = priceListId,
                ProductId = productId,
                PriceIRR = 1,
                ValidFrom = validFrom,
                ValidTo = validFrom.AddSeconds(-1)
            });
            await db.SaveChangesAsync();
        });
    }

    private async Task<(int PriceListId, int ProductId)> SeedPriceScopeAsync()
    {
        await using var db = _fixture.CreateDbContext();
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var category = new Category
        {
            Name = $"pricing-category-{suffix}",
            Name_fa = $"pricing-category-fa-{suffix}"
        };
        var unit = new Unit
        {
            Name = $"pricing-unit-{suffix}",
            Name_fa = $"pricing-unit-fa-{suffix}",
            Symbol = "pc"
        };
        var priceList = new PriceList
        {
            Name = $"pricing-list-{suffix}",
            Currency = "IRR",
            IsActive = true
        };
        db.AddRange(category, unit, priceList);
        await db.SaveChangesAsync();

        var product = new Product
        {
            SKU = $"PRICE-{suffix}",
            NameFa = $"Pricing Product {suffix}",
            CategoryId = category.CategoryId,
            UnitId = unit.UnitId,
            IsActive = true
        };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return (priceList.PriceListId, product.ProductId);
    }
}
