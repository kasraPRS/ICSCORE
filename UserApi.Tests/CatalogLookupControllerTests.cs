using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Controllers;
using UserApi.Core.Models;
using UserApi.Data;
using UserApi.Services.Cache;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class CatalogLookupControllerTests
{
    private readonly PostgresFixture _fixture;

    public CatalogLookupControllerTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task BrandUpdate_RejectsDuplicateEnglishNameEvenWhenPersianNameDiffers()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearLookupsAsync(
            db,
            brandNames: ["phase8-brand-a", "phase8-brand-b"],
            persianNames: ["فاز۸ برند الف", "فاز۸ برند ب", "فاز۸ برند ج"]);
        db.Brands.AddRange(
            new Brand { Name = "phase8-brand-a", Name_fa = "فاز۸ برند الف" },
            new Brand { Name = "phase8-brand-b", Name_fa = "فاز۸ برند ب" });
        await db.SaveChangesAsync();
        var targetId = await db.Brands.Where(x => x.Name == "phase8-brand-b").Select(x => x.BrandId).SingleAsync();
        var controller = CreateBrandController(db);

        var result = await controller.UpdateBrand(
            targetId,
            new BrandController.UpdateBrandDto("phase8-brand-a", "فاز۸ برند ج", null, false, null),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task BrandCreate_RequiresPersianName()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearLookupsAsync(db, brandNames: ["phase8-brand-required"]);
        var controller = CreateBrandController(db);

        var result = await controller.CreateBrand(
            new BrandController.CreateBrandDto("phase8-brand-required", "", null, false, null),
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Name_fa is required", badRequest.Value);
    }

    [Fact]
    public async Task UnitUpdate_AllowsSameUnitNameAndUpdatesPersianNameAndDescription()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearLookupsAsync(db, unitNames: ["phase8-unit"], persianNames: ["واحد فاز۸", "واحد فاز۸ جدید"]);
        db.Units.Add(new Unit { Name = "phase8-unit", Name_fa = "واحد فاز۸", Symbol = "p8" });
        await db.SaveChangesAsync();
        var unitId = await db.Units.Where(x => x.Name == "phase8-unit").Select(x => x.UnitId).SingleAsync();
        var controller = CreateUnitController(db);

        var result = await controller.UpdateUnit(
            unitId,
            new UnitController.UpdateUnitDto("phase8-unit", "p8n", "واحد فاز۸ جدید", "updated"),
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        var saved = await db.Units.AsNoTracking().SingleAsync(x => x.UnitId == unitId);
        Assert.Equal("واحد فاز۸ جدید", saved.Name_fa);
        Assert.Equal("updated", saved.Description);
        Assert.Equal("p8n", saved.Symbol);
    }

    [Fact]
    public async Task UnitUpdate_RejectsDuplicatePersianName()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearLookupsAsync(db, unitNames: ["phase8-unit-a", "phase8-unit-b"], persianNames: ["واحد الف", "واحد ب"]);
        db.Units.AddRange(
            new Unit { Name = "phase8-unit-a", Name_fa = "واحد الف" },
            new Unit { Name = "phase8-unit-b", Name_fa = "واحد ب" });
        await db.SaveChangesAsync();
        var unitId = await db.Units.Where(x => x.Name == "phase8-unit-b").Select(x => x.UnitId).SingleAsync();
        var controller = CreateUnitController(db);

        var result = await controller.UpdateUnit(
            unitId,
            new UnitController.UpdateUnitDto("phase8-unit-b-new", "b", "واحد الف", null),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task SupplierGetById_WhenMissing_ReturnsNotFound()
    {
        await using var db = _fixture.CreateDbContext();
        var controller = CreateSupplierController(db);

        var result = await controller.GetSupplierById(-987654, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task SupplierCreate_RejectsDuplicatePersianName()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearLookupsAsync(db, supplierNames: ["phase8-supplier-a"], persianNames: ["تامین کننده فاز۸"]);
        db.Suppliers.Add(new Supplier { Name = "phase8-supplier-a", Name_fa = "تامین کننده فاز۸" });
        await db.SaveChangesAsync();
        var controller = CreateSupplierController(db);

        var result = await controller.CreateSupplier(
            new SupplierController.CreateSupplierDto(
                "phase8-supplier-b",
                "تامین کننده فاز۸",
                "021",
                false,
                "Tehran",
                null),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    private static BrandController CreateBrandController(ApiDbContext db) =>
        new(db, CreateInvalidation(db));

    private static UnitController CreateUnitController(ApiDbContext db) =>
        new(db, CreateInvalidation(db));

    private static SupplierController CreateSupplierController(ApiDbContext db) =>
        new(db, CreateInvalidation(db));

    private static CacheInvalidationService CreateInvalidation(ApiDbContext db) =>
        new(new NullCacheService(), db);

    private static async Task ClearLookupsAsync(
        ApiDbContext db,
        string[]? brandNames = null,
        string[]? persianNames = null,
        string[]? unitNames = null,
        string[]? supplierNames = null)
    {
        brandNames ??= [];
        persianNames ??= [];
        unitNames ??= [];
        supplierNames ??= [];

        await db.Brands
            .Where(x => brandNames.Contains(x.Name) || persianNames.Contains(x.Name_fa))
            .ExecuteDeleteAsync();
        await db.Units
            .Where(x => unitNames.Contains(x.Name) || persianNames.Contains(x.Name_fa))
            .ExecuteDeleteAsync();
        await db.Suppliers
            .Where(x => supplierNames.Contains(x.Name) || persianNames.Contains(x.Name_fa))
            .ExecuteDeleteAsync();
    }
}
