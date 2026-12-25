using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UserApi.Controllers;

namespace UserApi.Tests;

public sealed class CatalogApiContractTests
{
    [Fact]
    public void CatalogWriteContracts_DoNotExposePersistenceControlledFields()
    {
        var requestTypes = new[]
        {
            typeof(BrandController.CreateBrandDto),
            typeof(BrandController.UpdateBrandDto),
            typeof(StoreController.CreateStoreDto),
            typeof(StoreController.UpdateStoreDto),
            typeof(UnitController.CreateUnitDto),
            typeof(UnitController.UpdateUnitDto),
            typeof(SupplierController.CreateSupplierDto),
            typeof(SupplierController.UpdateSupplierDto),
            typeof(AdminCatalogController.CreatePriceListDto),
            typeof(AdminCatalogController.UpdatePriceListDto)
        };
        var persistenceControlled = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Id",
            "BrandId",
            "StoreId",
            "UnitId",
            "SupplierId",
            "PriceListId",
            "Priority",
            "Version",
            "ValidFromUtc",
            "ValidToUtc",
            "CreatedAtUtc",
            "UpdatedAtUtc",
            "Products",
            "InventoryLots",
            "ProductPrices"
        };

        Assert.All(
            requestTypes,
            requestType => Assert.DoesNotContain(
                requestType.GetProperties(),
                property => persistenceControlled.Contains(property.Name)));
    }

    [Fact]
    public void CatalogReadContracts_DeclareOpenApiSchemasAndExcludeNavigations()
    {
        AssertResponseSchema<BrandController>(
            nameof(BrandController.Brands),
            typeof(IReadOnlyList<BrandController.BrandListItemDto>));
        AssertResponseSchema<BrandController>(
            nameof(BrandController.Brand),
            typeof(BrandController.BrandDetailDto));
        AssertResponseSchema<StoreController>(
            nameof(StoreController.Stores),
            typeof(IReadOnlyList<StoreController.StoreListItemDto>));
        AssertResponseSchema<StoreController>(
            nameof(StoreController.Store),
            typeof(StoreController.StoreDetailDto));
        AssertResponseSchema<UnitController>(
            nameof(UnitController.Units),
            typeof(IReadOnlyList<UnitController.UnitListItemDto>));
        AssertResponseSchema<UnitController>(
            nameof(UnitController.Unit),
            typeof(UnitController.UnitDetailDto));
        AssertResponseSchema<SupplierController>(
            nameof(SupplierController.GetAllSuppliers),
            typeof(IReadOnlyList<SupplierController.SupplierListItemDto>));
        AssertResponseSchema<SupplierController>(
            nameof(SupplierController.GetSupplierById),
            typeof(SupplierController.SupplierDetailDto));
        AssertResponseSchema<AdminCatalogController>(
            nameof(AdminCatalogController.PriceLists),
            typeof(IReadOnlyList<AdminCatalogController.PriceListItemDto>));
        AssertResponseSchema<AdminCatalogController>(
            nameof(AdminCatalogController.PriceList),
            typeof(AdminCatalogController.PriceListDetailDto));

        var json = JsonSerializer.Serialize(
            new BrandController.BrandDetailDto(1, "brand", "برند", "IR", true, "description"),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.DoesNotContain("products", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("inventoryLots", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("productPrices", json, StringComparison.OrdinalIgnoreCase);
    }

    private static void AssertResponseSchema<TController>(string methodName, Type responseType)
    {
        var method = typeof(TController).GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public);
        Assert.NotNull(method);
        var response = method!
            .GetCustomAttributes<ProducesResponseTypeAttribute>()
            .Single(attribute => attribute.StatusCode == StatusCodes.Status200OK);
        Assert.Equal(responseType, response.Type);
    }
}
