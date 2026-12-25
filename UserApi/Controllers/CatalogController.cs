using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Interfaces.Pricing;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs;
using UserApi.Core.Models.Enums;
using UserApi.Core.Models.Pricing;
using UserApi.Data;
using UserApi.Helper;
using UserApi.Services.Cache;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace UserApi.Controllers
{
    /// <summary>
    /// Public catalog APIs for the website/app (end-users).
    /// End-user does NOT need to know relational entities; they just read the catalog.
    /// </summary>
    [ApiController]
    [Route("api/catalog")]
    public class CatalogController : ControllerBase
    {
        private static readonly JsonSerializerOptions CacheJsonOptions = new(JsonSerializerDefaults.Web);
        private readonly ApiDbContext _db;
        private readonly ICacheService _cache;
        private readonly CacheInvalidationService _invalidation;
        private readonly IPricingEngine _pricing;
        public CatalogController(ApiDbContext db, ICacheService cache, CacheInvalidationService invalidation, IPricingEngine pricing)
        {
            _db = db;
            _cache = cache;
            _invalidation = invalidation;
            _pricing = pricing;
        }

        [HttpGet("allCategories")]
        public async Task<IActionResult> AllCategories(CancellationToken ct)
        {
            var items = await _db.Categories.AsNoTracking()
                .Select(category => new CategoryTreeDto
                {
                    CategoryId = category.CategoryId,
                    ParentCategoryId = category.ParentCategoryId,
                    Name = category.Name,
                    Name_fa = category.Name_fa,
                    IconName = category.IconName,
                    Description = category.Description
                })
                .ToListAsync(ct);
            // var categoriesTree = TreeHelper.BuildTree(items);
            return Ok(items);
        }

        [HttpGet("categories")]
        public async Task<IActionResult> Categories(CancellationToken ct)
        {
            var version = await _invalidation.GetVersionAsync(CacheKeys.CategoryTreeVersion, ct);
            var key = CacheKeys.CategoryTree(version);
            var cached = await _cache.GetAsync<List<CategoryTreeDto>>(key, ct);
            if (cached is not null) return Ok(cached);

            var items = await _db.Categories.AsNoTracking()
                .OrderBy(x => x.ParentCategoryId).ThenBy(category => category.Name)
                .Select(category => new CategoryTreeDto
                {
                    CategoryId = category.CategoryId,
                    ParentCategoryId = category.ParentCategoryId,
                    Name = category.Name,
                    Name_fa = category.Name_fa,
                    IconName = category.IconName,
                    Description = category.Description
                })
                .ToListAsync(ct);
            var categoriesTree = TreeHelper.BuildTree(items);
            await _cache.SetAsync(key, categoriesTree, CacheTtls.CategoryTree, ct);
            return Ok(categoriesTree);
        }

[HttpGet("baskets")]        
public async Task<IActionResult> List(
    [FromQuery] string? q,
    [FromQuery] int? categoryId,
    [FromQuery] BasketTier? tier,
    [FromQuery] bool? isPublished,
    [FromQuery] bool? isActive,
    [FromQuery] bool? isDefault,
    [FromQuery] bool? isQuickExpire,
    [FromQuery] int? persons,
    CancellationToken ct)
{
    var listVersion = await _invalidation.GetVersionAsync(CacheKeys.BasketsListVersion, ct);
    var filtersHash = CacheKeys.HashFilters(q, categoryId, isPublished, isActive, isDefault, persons);
    var listKey = CacheKeys.BasketsList(
        listVersion,
        tier?.ToString() ?? "all",
        isQuickExpire,
        1,
        int.MaxValue,
        filtersHash);
    var cached = await _cache.GetAsync<JsonElement?>(listKey, ct);
    if (cached.HasValue) return Ok(cached.Value);

    var query = _db.ShoppingBaskets.AsNoTracking()
        .OrderByDescending(x => x.ShoppingBasketId)
        .AsQueryable();

    if (!string.IsNullOrWhiteSpace(q))
    {
        var s = q.Trim();
        query = query.Where(x => x.Title.Contains(s) || 
                                 (x.Description != null && x.Description.Contains(s)));
    }

    if (categoryId is not null)
        query = query.Where(x => x.BasketCategoryId == categoryId);

    if (tier is not null)
        query = query.Where(x => x.Tier == tier);

    if (isPublished is not null)
        query = query.Where(x => x.IsPublished == isPublished);

    if (isActive is not null)
        query = query.Where(x => x.IsActive == isActive);

    if (isDefault is not null)
        query = query.Where(x => x.IsDefault == isDefault);

    if (isQuickExpire is not null)
        query = query.Where(x => x.IsQuickExpire == isQuickExpire);

    if (persons is not null)
        query = query.Where(x => x.MinPersons <= persons && x.MaxPersons >= persons);

    var baskets = await query
        .Select(x => new
        {
            x.ShoppingBasketId,
            x.Title,
            x.Description,
            x.BasketCategoryId,
            Category = x.BasketCategory.Name,
            x.Tier,
            x.MinPersons,
            x.MaxPersons,
            x.SuggestedPersons,
            x.IsDefault,
            x.IsQuickExpire,
            x.IsPublished,
            x.IsActive,
            x.MinTotalPriceIRR,
            x.MaxTotalPriceIRR,
            x.PublishFrom,
            x.PublishTo,
            x.CreatedAt,

            ItemCount = x.Items.Count,

            Brands = x.Items
                .Where(i => i.Product.Brand != null)
                .Select(i => new
                {
                    BrandId = i.Product.BrandId,
                    BrandName = i.Product.Brand!.Name,
                    BrandNameFa = i.Product.Brand!.Name_fa
                })
                .Distinct()
                .ToList()
        })
        .ToListAsync(ct);

    await _cache.SetAsync(
        listKey,
        JsonSerializer.SerializeToElement(baskets, CacheJsonOptions),
        CacheTtls.Basket,
        ct);
    return Ok(baskets);
}


        [HttpGet("baskets/{id:int}")]
            public async Task<IActionResult> Get(int id, CancellationToken ct)
        {
            var basket = await _db.ShoppingBaskets.AsNoTracking()
                .Include(x => x.BasketCategory)
                .Include(x => x.Items)
                    .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.Brand)
                .FirstOrDefaultAsync(x => x.ShoppingBasketId == id, ct);

            if (basket == null) return NotFound();

            var pricing = await _pricing.CalculateAsync(
                new PricingRequest(
                    null,
                    basket.ShoppingBasketId,
                    basket.Items.Select(i => new PricingRequestItem(i.ProductId, i.Quantity)).ToList(),
                    null,
                    null),
                ct);
            var lineMap = pricing.Lines.ToDictionary(x => x.ProductId);

            var items = basket.Items
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.ShoppingBasketItemId)
                .Select(i =>
                {
                    var line = lineMap[i.ProductId];
                    var unitPrice = line.EffectiveUnitPrice;
                    var lineTotal = line.NetAmount;

                    var outOfRange =
                        (i.MinAllowedUnitPriceIRR.HasValue && unitPrice < i.MinAllowedUnitPriceIRR.Value) ||
                        (i.MaxAllowedUnitPriceIRR.HasValue && unitPrice > i.MaxAllowedUnitPriceIRR.Value);

                    return new
                    {
                        i.ShoppingBasketItemId,
                        i.ProductId,
                        ProductName = i.Product.NameFa,
                        i.Product.SKU,

                        BrandId = i.Product.BrandId,
                        BrandName = i.Product.Brand != null ? i.Product.Brand.Name : null,
                        BrandNameFa = i.Product.Brand != null ? i.Product.Brand.Name_fa : null,


                        i.Quantity,
                        i.SortOrder,
                        i.IsRequired,
                        i.AutoInclude,
                        i.MinAllowedUnitPriceIRR,
                        i.MaxAllowedUnitPriceIRR,
                        i.Note,
                        UnitPriceIRR = unitPrice,
                        LineTotalIRR = lineTotal,
                        PriceOutOfRange = outOfRange
                    };
                })
                .ToList();

            var totalInRange =
                (!basket.MinTotalPriceIRR.HasValue || pricing.GrandTotal >= basket.MinTotalPriceIRR.Value) &&
                (!basket.MaxTotalPriceIRR.HasValue || pricing.GrandTotal <= basket.MaxTotalPriceIRR.Value);

            var response = new
            {
                basket.ShoppingBasketId,
                basket.Title,
                basket.Description,
                basket.BasketCategoryId,
                Category = basket.BasketCategory.Name,
                basket.Tier,
                basket.MinPersons,
                basket.MaxPersons,
                basket.SuggestedPersons,
                basket.IsDefault,
                basket.IsQuickExpire,
                basket.IsPublished,
                basket.IsActive,
                basket.MinTotalPriceIRR,
                basket.MaxTotalPriceIRR,
                basket.PublishFrom,
                basket.PublishTo,
                basket.CreatedAt,
                basket.UpdatedAt,
                TotalPriceIRR = pricing.GrandTotal,
                TotalPriceInRange = totalInRange,
                Pricing = pricing,
                Items = items
            };
            return Ok(response);
        }
       
       
        /// <summary>
        /// Products list for end-users.
        /// - only active products
        /// - returns resolved labels (category/brand/unit)
        /// - returns one active price for a selected pricelist (default: Regular if exists, else first active)
        /// - returns total qty on hand (sum of lots) optionally filtered by storeId
        /// </summary>
        [HttpGet("products")]
        public async Task<IActionResult> Products(
            [FromQuery] string? q,
            [FromQuery] int? categoryId,
            [FromQuery] int? brandId,
            [FromQuery] int? storeId,
            [FromQuery] int? priceListId,
            CancellationToken ct)
        {
            var listVersion = await _invalidation.GetVersionAsync(CacheKeys.ProductsListVersion, ct);
            var listKey = CacheKeys.ProductsList(
                listVersion, categoryId, 1, int.MaxValue,
                CacheKeys.HashFilters(q, brandId, storeId, priceListId));
            var cached = await _cache.GetAsync<JsonElement?>(listKey, ct);
            if (cached.HasValue)
                return Ok(await RefreshProductListInventoryAsync(cached.Value, storeId, ct));

            // Choose a default pricelist
            int? plId = priceListId;
            if (plId is null)
            {
                plId = await _db.PriceLists.AsNoTracking()
                    .Where(x => x.IsActive)
                    .OrderByDescending(x => x.Name == "Regular")
                    .ThenBy(x => x.PriceListId)
                    .Select(x => (int?)x.PriceListId)
                    .FirstOrDefaultAsync(ct);
            }

            var query = _db.Products.AsNoTracking()
                .Where(p => p.IsActive)
                .Include(p => p.Brand)
                .Include(p => p.Category)
                .Include(p => p.Unit)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(q))
            {
                var s = q.Trim();
                query = query.Where(x => x.SKU.Contains(s) || x.NameFa.Contains(s) || (x.NameEn != null && x.NameEn.Contains(s)));
            }
            if (categoryId is not null) query = query.Where(x => x.CategoryId == categoryId);
            if (brandId is not null) query = query.Where(x => x.BrandId == brandId);

            var items = await query
                .Select(p => new
                {
                    p.ProductId,
                    p.SKU,
                    p.NameFa,
                    p.NameEn,
                    Category = new { p.CategoryId, Name = p.Category.Name },
                    Brand = p.BrandId != null ? new { p.BrandId, Name = p.Brand.Name } : null,
                    Unit = new { p.UnitId, Name = p.Unit.Name, p.Unit.Symbol },
                    p.NetWeightValue,
                    p.NetWeightUnit,
                    p.IsPerishable,
                    p.MinStockAlert,
                    // active price for selected pricelist
                    Price = plId == null
                        ? null
                        : _db.ProductPrices
                            .Where(pp => pp.ProductId == p.ProductId && pp.PriceListId == plId && pp.ValidTo == null)
                            .OrderByDescending(pp => pp.ValidFrom)
                            .Select(pp => (long?)pp.PriceIRR)
                            .FirstOrDefault(),
                    QtyOnHand = _db.InventoryLots
                        .Where(l => l.ProductId == p.ProductId && (storeId == null || l.StoreId == storeId))
                        .Select(l => (decimal?)(l.QtyOnHand - l.ReservedQuantity))
                        .Sum() ?? 0m
                })
                .ToListAsync(ct);

            var response = new { priceListId = plId, items };
            await _cache.SetAsync(
                listKey,
                JsonSerializer.SerializeToElement(response, CacheJsonOptions),
                CacheTtls.ProductList,
                ct);
            return Ok(response);
        }

        [HttpGet("products/{id:int}")]
        public async Task<IActionResult> ProductDetails(int id, [FromQuery] int? priceListId, [FromQuery] int? storeId, CancellationToken ct)
        {
            var useCache = priceListId is null && storeId is null;
            if (useCache)
            {
                var cached = await _cache.GetAsync<JsonElement?>(CacheKeys.Product(id), ct);
                if (cached.HasValue)
                    return Ok(await RefreshProductVolatileFieldsAsync(cached.Value, id, null, ct));
            }

            var p = await _db.Products.AsNoTracking()
                .Where(x => x.IsActive && x.ProductId == id)
                .Include(x => x.Brand)
                .Include(x => x.Category)
                .Include(x => x.Unit)
                .Include(x => x.Barcodes)
                .FirstOrDefaultAsync(ct);

            if (p == null) return NotFound();

            int? plId = priceListId;
            if (plId is null)
            {
                plId = await _db.PriceLists.AsNoTracking()
                    .Where(x => x.IsActive)
                    .OrderByDescending(x => x.Name == "Regular")
                    .ThenBy(x => x.PriceListId)
                    .Select(x => (int?)x.PriceListId)
                    .FirstOrDefaultAsync(ct);
            }

            var price = plId == null ? null : await _db.ProductPrices.AsNoTracking()
                .Where(pp => pp.ProductId == id && pp.PriceListId == plId && pp.ValidTo == null)
                .OrderByDescending(pp => pp.ValidFrom)
                .Select(pp => (long?)pp.PriceIRR)
                .FirstOrDefaultAsync(ct);

            var qty = await _db.InventoryLots.AsNoTracking()
                .Where(l => l.ProductId == id && (storeId == null || l.StoreId == storeId))
                .Select(l => (decimal?)(l.QtyOnHand - l.ReservedQuantity))
                .SumAsync(ct) ?? 0m;

            var response = new
            {
                p.ProductId,
                p.SKU,
                p.NameFa,
                p.NameEn,
                Category = new { p.CategoryId, Name = p.Category.Name },
                Brand = p.BrandId != null ? new { p.BrandId, Name = p.Brand.Name } : null,
                Unit = new { p.UnitId, Name = p.Unit.Name, p.Unit.Symbol },
                p.NetWeightValue,
                p.NetWeightUnit,
                p.IsPerishable,
                p.MinStockAlert,
                PriceListId = plId,
                PriceIRR = price,
                QtyOnHand = qty,
                Barcodes = p.Barcodes.OrderByDescending(b => b.IsPrimary).Select(b => new { b.Barcode, b.IsPrimary })
            };
            if (useCache)
            {
                var cacheDto = JsonSerializer.SerializeToElement(response, CacheJsonOptions);
                await _cache.SetAsync(CacheKeys.Product(id), cacheDto, CacheTtls.ProductDetail, ct);
            }
            return Ok(response);
        }

        private async Task<JsonNode> RefreshProductVolatileFieldsAsync(
            JsonElement cached,
            int productId,
            int? storeId,
            CancellationToken ct)
        {
            var qty = await _db.InventoryLots.AsNoTracking()
                .Where(x => x.ProductId == productId && (storeId == null || x.StoreId == storeId))
                .Select(x => (decimal?)(x.QtyOnHand - x.ReservedQuantity))
                .SumAsync(ct) ?? 0m;
            var node = JsonNode.Parse(cached.GetRawText())!.AsObject();
            var priceListId = node["priceListId"]?.GetValue<int?>();
            var price = priceListId is null
                ? null
                : await _db.ProductPrices.AsNoTracking()
                    .Where(x => x.ProductId == productId && x.PriceListId == priceListId && x.ValidTo == null)
                    .OrderByDescending(x => x.ValidFrom)
                    .Select(x => (long?)x.PriceIRR)
                    .FirstOrDefaultAsync(ct);
            node["qtyOnHand"] = qty;
            node["priceIRR"] = price;
            return node;
        }

        private async Task<JsonNode> RefreshProductListInventoryAsync(
            JsonElement cached,
            int? storeId,
            CancellationToken ct)
        {
            var root = JsonNode.Parse(cached.GetRawText())!.AsObject();
            if (root["items"] is not JsonArray items) return root;

            var productIds = items
                .OfType<JsonObject>()
                .Select(x => x["productId"]?.GetValue<int>() ?? 0)
                .Where(x => x > 0)
                .ToArray();
            var quantities = await _db.InventoryLots.AsNoTracking()
                .Where(x => productIds.Contains(x.ProductId) && (storeId == null || x.StoreId == storeId))
                .GroupBy(x => x.ProductId)
                .Select(x => new { ProductId = x.Key, Qty = x.Sum(y => y.QtyOnHand - y.ReservedQuantity) })
                .ToDictionaryAsync(x => x.ProductId, x => x.Qty, ct);
            var priceListId = root["priceListId"]?.GetValue<int?>();
            var prices = priceListId is null
                ? new Dictionary<int, long?>()
                : await _db.ProductPrices.AsNoTracking()
                    .Where(x => productIds.Contains(x.ProductId) && x.PriceListId == priceListId && x.ValidTo == null)
                    .GroupBy(x => x.ProductId)
                    .Select(group => new
                    {
                        ProductId = group.Key,
                        Price = group.OrderByDescending(x => x.ValidFrom).Select(x => (long?)x.PriceIRR).FirstOrDefault()
                    })
                    .ToDictionaryAsync(x => x.ProductId, x => x.Price, ct);

            foreach (var item in items.OfType<JsonObject>())
            {
                var productId = item["productId"]?.GetValue<int>() ?? 0;
                item["qtyOnHand"] = quantities.GetValueOrDefault(productId);
                item["price"] = prices.GetValueOrDefault(productId);
            }
            return root;
        }
    }
}
