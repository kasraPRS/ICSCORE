using Microsoft.EntityFrameworkCore;
using Npgsql;
using UserApi.Core.Models;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class CatalogBusinessKeyTests
{
    private readonly PostgresFixture _fixture;

    public CatalogBusinessKeyTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task NormalizedCatalogBusinessKeys_RejectDuplicates()
    {
        await using var db = _fixture.CreateDbContext();
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var brand = new Brand
        {
            Name = $"brand-{suffix}",
            Name_fa = $"brand-fa-{suffix}"
        };
        db.Brands.Add(brand);
        await db.SaveChangesAsync();

        var duplicateBrand = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                 INSERT INTO "Brands" ("Name", "Name_fa", "IsPremium")
                 VALUES ({"  BRAND-" + suffix.ToUpperInvariant() + "  "}, {"duplicate-fa-" + suffix}, false)
                 """));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, duplicateBrand.SqlState);

        var category = new Category
        {
            Name = $"barcode-category-{suffix}",
            Name_fa = $"barcode-category-fa-{suffix}"
        };
        var unit = new Unit
        {
            Name = $"barcode-unit-{suffix}",
            Name_fa = $"barcode-unit-fa-{suffix}",
            Symbol = "ea"
        };
        db.AddRange(category, unit);
        await db.SaveChangesAsync();

        var product1 = NewProduct($"BARCODE-A-{suffix}", category.CategoryId, unit.UnitId);
        var product2 = NewProduct($"BARCODE-B-{suffix}", category.CategoryId, unit.UnitId);
        db.AddRange(product1, product2);
        await db.SaveChangesAsync();

        var barcode = $"626{Random.Shared.NextInt64(100_000_000_000, 999_999_999_999)}";
        db.ProductBarcodes.Add(new ProductBarcode
        {
            ProductId = product1.ProductId,
            Barcode = barcode
        });
        await db.SaveChangesAsync();

        var duplicateBarcode = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                 INSERT INTO "ProductBarcodes" ("ProductId", "Barcode", "BarcodeType", "IsPrimary")
                 VALUES ({product2.ProductId}, {" " + barcode + " "}, 'EAN', false)
                 """));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, duplicateBarcode.SqlState);
    }

    [Fact]
    public async Task CatalogBusinessKeyIndexes_AreInstalled()
    {
        await using var db = _fixture.CreateDbContext();
        var expected = new[]
        {
            "UX_Brands_NormalizedName",
            "UX_Categories_NormalizedName",
            "UX_Units_NormalizedName",
            "UX_Suppliers_NormalizedName",
            "UX_Stores_NormalizedName",
            "UX_PriceLists_NormalizedName",
            "UX_Products_NormalizedSKU",
            "UX_ProductBarcodes_GlobalBarcode"
        };

        var installed = await db.Database
            .SqlQueryRaw<string>(
                """
                SELECT indexname AS "Value"
                FROM pg_indexes
                WHERE schemaname = current_schema()
                  AND indexname LIKE 'UX_%'
                """)
            .ToListAsync();

        Assert.All(expected, indexName => Assert.Contains(indexName, installed));
    }

    private static Product NewProduct(string sku, int categoryId, int unitId) => new()
    {
        SKU = sku,
        NameFa = sku,
        CategoryId = categoryId,
        UnitId = unitId,
        IsActive = true
    };
}
