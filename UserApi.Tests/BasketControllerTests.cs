using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Controllers;
using UserApi.Core.Interfaces.Pricing;
using UserApi.Core.Models;
using UserApi.Core.Models.Enums;
using UserApi.Core.Models.Pricing;
using UserApi.Data;
using UserApi.Services.Cache;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class BasketControllerTests
{
    private readonly PostgresFixture _fixture;

    public BasketControllerTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Create_PublishedBasketWithoutItems_ReturnsBadRequestAndDoesNotPersist()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetBasketDataAsync(db);
        var category = await SeedBasketCategoryAsync(db);
        var controller = CreateAdminController(db);

        var result = await controller.Create(new AdminBasketsController.CreateBasketDto
        {
            Title = Unique("published-empty"),
            BasketCategoryId = category.BasketCategoryId,
            Tier = BasketTier.Standard,
            MinPersons = 1,
            MaxPersons = 2,
            IsPublished = true
        }, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Published basket must contain at least one item", badRequest.Value);
        Assert.False(await db.ShoppingBaskets.AnyAsync(x => x.BasketCategoryId == category.BasketCategoryId));
    }

    [Fact]
    public async Task SetPublish_EmptyBasket_ReturnsBadRequestAndKeepsDraft()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetBasketDataAsync(db);
        var category = await SeedBasketCategoryAsync(db);
        var basket = await SeedBasketAsync(db, category.BasketCategoryId, isPublished: false);
        var controller = CreateAdminController(db);

        var result = await controller.SetPublish(
            basket.ShoppingBasketId,
            new AdminBasketsController.SetPublishDto(true),
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Published basket must contain at least one item", badRequest.Value);
        Assert.False(await db.ShoppingBaskets
            .Where(x => x.ShoppingBasketId == basket.ShoppingBasketId)
            .Select(x => x.IsPublished)
            .SingleAsync());
    }

    [Fact]
    public async Task Update_PublishedBasketWithoutItems_ReturnsBadRequestAndKeepsDraft()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetBasketDataAsync(db);
        var category = await SeedBasketCategoryAsync(db);
        var basket = await SeedBasketAsync(db, category.BasketCategoryId, isPublished: false);
        var controller = CreateAdminController(db);

        var result = await controller.Update(
            basket.ShoppingBasketId,
            new AdminBasketsController.UpdateBasketDto
            {
                Title = basket.Title,
                BasketCategoryId = category.BasketCategoryId,
                Tier = basket.Tier,
                MinPersons = basket.MinPersons,
                MaxPersons = basket.MaxPersons,
                IsPublished = true,
                IsActive = true
            },
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Published basket must contain at least one item", badRequest.Value);
        Assert.False(await db.ShoppingBaskets
            .Where(x => x.ShoppingBasketId == basket.ShoppingBasketId)
            .Select(x => x.IsPublished)
            .SingleAsync());
    }

    [Fact]
    public async Task RemoveItem_PublishedBasketLastItem_ReturnsBadRequestAndKeepsItem()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetBasketDataAsync(db);
        var category = await SeedBasketCategoryAsync(db);
        var product = await SeedProductAsync(db);
        var basket = await SeedBasketAsync(db, category.BasketCategoryId, isPublished: true);
        var item = new ShoppingBasketItem
        {
            ShoppingBasketId = basket.ShoppingBasketId,
            ProductId = product.ProductId,
            Quantity = 1,
            IsRequired = true,
            AutoInclude = true
        };
        db.shoppingBasketItems.Add(item);
        await db.SaveChangesAsync();
        var controller = CreateAdminController(db);

        var result = await controller.RemoveItem(
            basket.ShoppingBasketId,
            item.ShoppingBasketItemId,
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Published basket items cannot be changed", badRequest.Value);
        Assert.True(await db.shoppingBasketItems.AnyAsync(x => x.ShoppingBasketItemId == item.ShoppingBasketItemId));
    }

    [Fact]
    public async Task Create_WithInactiveProduct_ReturnsBadRequestAndDoesNotPersist()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetBasketDataAsync(db);
        var category = await SeedBasketCategoryAsync(db);
        var product = await SeedProductAsync(db, isActive: false);
        var controller = CreateAdminController(db);

        var result = await controller.Create(new AdminBasketsController.CreateBasketDto
        {
            Title = Unique("inactive-product"),
            BasketCategoryId = category.BasketCategoryId,
            Tier = BasketTier.Standard,
            MinPersons = 1,
            MaxPersons = 2,
            Items =
            [
                new AdminBasketsController.CreateBasketItemDto
                {
                    ProductId = product.ProductId,
                    Quantity = 1
                }
            ]
        }, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("One or more ProductId values are inactive", badRequest.Value);
        Assert.False(await db.ShoppingBaskets.AnyAsync(x => x.BasketCategoryId == category.BasketCategoryId));
    }

    [Fact]
    public async Task Create_WithTooPreciseQuantity_ReturnsBadRequest()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetBasketDataAsync(db);
        var category = await SeedBasketCategoryAsync(db);
        var product = await SeedProductAsync(db);
        var controller = CreateAdminController(db);

        var result = await controller.Create(new AdminBasketsController.CreateBasketDto
        {
            Title = Unique("precise-qty"),
            BasketCategoryId = category.BasketCategoryId,
            Tier = BasketTier.Standard,
            MinPersons = 1,
            MaxPersons = 2,
            Items =
            [
                new AdminBasketsController.CreateBasketItemDto
                {
                    ProductId = product.ProductId,
                    Quantity = 1.0001m
                }
            ]
        }, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal($"Quantity precision must be 3 decimal places or fewer for ProductId={product.ProductId}", badRequest.Value);
    }

    [Fact]
    public async Task AddItem_WithInactiveProduct_ReturnsBadRequest()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetBasketDataAsync(db);
        var category = await SeedBasketCategoryAsync(db);
        var basket = await SeedBasketAsync(db, category.BasketCategoryId, isPublished: false);
        var product = await SeedProductAsync(db, isActive: false);
        var controller = CreateAdminController(db);

        var result = await controller.AddItem(
            basket.ShoppingBasketId,
            new AdminBasketsController.CreateBasketItemDto { ProductId = product.ProductId, Quantity = 1 },
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("One or more ProductId values are inactive", badRequest.Value);
        Assert.False(await db.shoppingBasketItems.AnyAsync(x => x.ShoppingBasketId == basket.ShoppingBasketId));
    }

    [Fact]
    public async Task AddItem_ToPublishedBasket_ReturnsBadRequest()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetBasketDataAsync(db);
        var category = await SeedBasketCategoryAsync(db);
        var product = await SeedProductAsync(db);
        var basket = await SeedBasketAsync(db, category.BasketCategoryId, isPublished: true);
        db.shoppingBasketItems.Add(new ShoppingBasketItem
        {
            ShoppingBasketId = basket.ShoppingBasketId,
            ProductId = product.ProductId,
            Quantity = 1
        });
        await db.SaveChangesAsync();
        var secondProduct = await SeedProductAsync(db);
        var controller = CreateAdminController(db);

        var result = await controller.AddItem(
            basket.ShoppingBasketId,
            new AdminBasketsController.CreateBasketItemDto { ProductId = secondProduct.ProductId, Quantity = 1 },
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Published basket items cannot be changed", badRequest.Value);
    }

    [Fact]
    public async Task SetPublish_WithInactiveExistingProduct_ReturnsBadRequestAndKeepsDraft()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetBasketDataAsync(db);
        var category = await SeedBasketCategoryAsync(db);
        var product = await SeedProductAsync(db, isActive: false);
        var basket = await SeedBasketAsync(db, category.BasketCategoryId, isPublished: false);
        db.shoppingBasketItems.Add(new ShoppingBasketItem
        {
            ShoppingBasketId = basket.ShoppingBasketId,
            ProductId = product.ProductId,
            Quantity = 1
        });
        await db.SaveChangesAsync();
        var controller = CreateAdminController(db);

        var result = await controller.SetPublish(
            basket.ShoppingBasketId,
            new AdminBasketsController.SetPublishDto(true),
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("One or more ProductId values are inactive", badRequest.Value);
        Assert.False(await db.ShoppingBaskets
            .Where(x => x.ShoppingBasketId == basket.ShoppingBasketId)
            .Select(x => x.IsPublished)
            .SingleAsync());
    }

    [Fact]
    public async Task UserList_HidesBasketWithInactiveProduct()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetBasketDataAsync(db);
        var category = await SeedBasketCategoryAsync(db);
        var product = await SeedProductAsync(db, isActive: false);
        var basket = await SeedBasketAsync(db, category.BasketCategoryId, isPublished: true);
        db.shoppingBasketItems.Add(new ShoppingBasketItem
        {
            ShoppingBasketId = basket.ShoppingBasketId,
            ProductId = product.ProductId,
            Quantity = 1
        });
        await db.SaveChangesAsync();
        var controller = new UserBasketsController(db, new ThrowingPricingEngine());

        var result = await controller.List(null, null, null, null, null, null, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var rows = Assert.IsAssignableFrom<IEnumerable<object>>(ok.Value);
        Assert.Empty(rows);
    }

    [Fact]
    public async Task PricingPreview_WithInactiveProduct_ReturnsNotFoundAndDoesNotCreateQuote()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetBasketDataAsync(db);
        var category = await SeedBasketCategoryAsync(db);
        var product = await SeedProductAsync(db, isActive: false);
        var basket = await SeedBasketAsync(db, category.BasketCategoryId, isPublished: true);
        db.shoppingBasketItems.Add(new ShoppingBasketItem
        {
            ShoppingBasketId = basket.ShoppingBasketId,
            ProductId = product.ProductId,
            Quantity = 1
        });
        await db.SaveChangesAsync();
        var controller = new UserBasketsController(db, new ThrowingPricingEngine());

        var result = await controller.PricingPreview(
            basket.ShoppingBasketId,
            new UserBasketsController.BasketPricingPreviewRequest(null, null, null),
            CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task DuplicateBasketItem_IsRejectedByPostgresConstraint()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetBasketDataAsync(db);
        var category = await SeedBasketCategoryAsync(db);
        var product = await SeedProductAsync(db);
        var basket = await SeedBasketAsync(db, category.BasketCategoryId, isPublished: false);
        db.shoppingBasketItems.AddRange(
            new ShoppingBasketItem { ShoppingBasketId = basket.ShoppingBasketId, ProductId = product.ProductId, Quantity = 1 },
            new ShoppingBasketItem { ShoppingBasketId = basket.ShoppingBasketId, ProductId = product.ProductId, Quantity = 2 });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task AdminGet_EmptyDraftBasket_DoesNotCallPricing()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetBasketDataAsync(db);
        var category = await SeedBasketCategoryAsync(db);
        var basket = await SeedBasketAsync(db, category.BasketCategoryId, isPublished: false);
        var controller = CreateAdminController(db);

        var result = await controller.Get(basket.ShoppingBasketId, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task UserList_HidesUnpublishedAndEmptyPublishedBaskets()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetBasketDataAsync(db);
        var category = await SeedBasketCategoryAsync(db);
        var emptyPublished = await SeedBasketAsync(db, category.BasketCategoryId, isPublished: true);
        await SeedBasketAsync(db, category.BasketCategoryId, isPublished: false);
        var controller = new UserBasketsController(db, new ThrowingPricingEngine());

        var result = await controller.List(
            q: null,
            categoryId: null,
            tier: null,
            persons: null,
            isQuickExpire: null,
            isDefault: null,
            ct: CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var rows = Assert.IsAssignableFrom<IEnumerable<object>>(ok.Value);
        Assert.Empty(rows);
        Assert.True(await db.ShoppingBaskets.AnyAsync(x => x.ShoppingBasketId == emptyPublished.ShoppingBasketId));
    }

    private static AdminBasketsController CreateAdminController(ApiDbContext db)
    {
        var cache = new NullCacheService();
        return new AdminBasketsController(db, new CacheInvalidationService(cache, db), new ThrowingPricingEngine());
    }

    private static async Task ResetBasketDataAsync(ApiDbContext db)
    {
        await db.shoppingBasketItems.ExecuteDeleteAsync();
        await db.ShoppingBaskets.ExecuteDeleteAsync();
        await db.BasketCategories.ExecuteDeleteAsync();
    }

    private static async Task<BasketCategory> SeedBasketCategoryAsync(ApiDbContext db)
    {
        var category = new BasketCategory { Name = Unique("basket-cat"), IsActive = true };
        db.BasketCategories.Add(category);
        await db.SaveChangesAsync();
        return category;
    }

    private static async Task<ShoppingBasket> SeedBasketAsync(ApiDbContext db, int categoryId, bool isPublished)
    {
        var basket = new ShoppingBasket
        {
            Title = Unique("basket"),
            BasketCategoryId = categoryId,
            Tier = BasketTier.Standard,
            MinPersons = 1,
            MaxPersons = 2,
            IsActive = true,
            IsPublished = isPublished,
            PublishFrom = DateTime.UtcNow.AddDays(-1),
            PublishTo = DateTime.UtcNow.AddDays(1)
        };
        db.ShoppingBaskets.Add(basket);
        await db.SaveChangesAsync();
        return basket;
    }

    private static async Task<Product> SeedProductAsync(ApiDbContext db, bool isActive = true)
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var category = new Category
        {
            Name = $"product-cat-{suffix}",
            Name_fa = $"دسته محصول {suffix}",
            IconName = "box"
        };
        var unit = new Unit
        {
            Name = $"unit-{suffix}",
            Name_fa = $"واحد {suffix}",
            Symbol = "u"
        };
        db.Categories.Add(category);
        db.Units.Add(unit);
        await db.SaveChangesAsync();

        var product = new Product
        {
            SKU = $"SKU-BASKET-{suffix}",
            NameFa = $"محصول سبد {suffix}",
            CategoryId = category.CategoryId,
            UnitId = unit.UnitId,
            IsActive = isActive
        };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return product;
    }

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    private sealed class ThrowingPricingEngine : IPricingEngine
    {
        public Task<PricingResult> CalculateAsync(PricingRequest request, CancellationToken ct = default) =>
            throw new InvalidOperationException("Pricing should not be called by this test.");

        public Task<PricingQuote> CreateQuoteAsync(PricingRequest request, CancellationToken ct = default) =>
            throw new InvalidOperationException("Pricing should not be called by this test.");

        public Task<PricingQuote> ValidateQuoteForCheckoutAsync(long quoteId, PricingRequest request, CancellationToken ct = default) =>
            throw new InvalidOperationException("Pricing should not be called by this test.");

        public bool IsExpired(PricingQuote quote) => false;

        public Task<PricingReconciliationResult> RepriceOrderAsync(int orderId, CancellationToken ct = default) =>
            throw new InvalidOperationException("Pricing should not be called by this test.");
    }
}
