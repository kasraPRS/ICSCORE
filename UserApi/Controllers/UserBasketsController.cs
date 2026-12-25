using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using UserApi.Core.Interfaces.Pricing;
using UserApi.Core.Models;
using UserApi.Core.Models.Enums;
using UserApi.Core.Models.Pricing;
using UserApi.Data;
namespace UserApi.Controllers
{
    [ApiController]
    [Route("api/baskets")]
    public class UserBasketsController : ControllerBase
    {
        private readonly ApiDbContext _db;
        private readonly IPricingEngine _pricing;

        public UserBasketsController(ApiDbContext db, IPricingEngine pricing)
        {
            _db = db;
            _pricing = pricing;
        }

        [HttpGet("categories")]
        public async Task<IActionResult> Categories(CancellationToken ct)
        {
            var items = await _db.BasketCategories.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .Select(x => new
                {
                    x.BasketCategoryId,
                    x.Name,
                    x.Description,
                    x.SortOrder
                })
                .ToListAsync(ct);

            return Ok(items);
        }

        [HttpGet]
        public async Task<IActionResult> List(
            [FromQuery] string? q,
            [FromQuery] int? categoryId,
            [FromQuery] BasketTier? tier,
            [FromQuery] int? persons,
            [FromQuery] bool? isQuickExpire,
            [FromQuery] bool? isDefault,
            CancellationToken ct)
        {
            var now = DateTime.UtcNow;

            var query = _db.ShoppingBaskets.AsNoTracking()
                .Include(x => x.BasketCategory)
                .Include(x => x.Items)
                .Where(x =>
                    x.IsPublished &&
                    x.IsActive &&
                    x.BasketCategory.IsActive &&
                    x.Items.Any() &&
                    !x.Items.Any(i => !i.Product.IsActive) &&
                    (x.PublishFrom == null || x.PublishFrom <= now) &&
                    (x.PublishTo == null || x.PublishTo >= now))
                .OrderByDescending(x => x.IsDefault)
                .ThenBy(x => x.Title)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(q))
            {
                var s = q.Trim();
                query = query.Where(x => x.Title.Contains(s) || (x.Description != null && x.Description.Contains(s)));
            }

            if (categoryId is not null)
                query = query.Where(x => x.BasketCategoryId == categoryId);

            if (tier is not null)
                query = query.Where(x => x.Tier == tier);

            if (persons is not null)
                query = query.Where(x => x.MinPersons <= persons && x.MaxPersons >= persons);

            if (isQuickExpire is not null)
                query = query.Where(x => x.IsQuickExpire == isQuickExpire);

            if (isDefault is not null)
                query = query.Where(x => x.IsDefault == isDefault);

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
                    x.MinTotalPriceIRR,
                    x.MaxTotalPriceIRR,
                    ItemCount = x.Items.Count
                })
                .ToListAsync(ct);

            var basketIds = baskets.Select(x => x.ShoppingBasketId).ToList();

            var items = await _db.shoppingBasketItems.AsNoTracking()
                .Where(x => basketIds.Contains(x.ShoppingBasketId))
                .ToListAsync(ct);

            var itemGroups = items.GroupBy(x => x.ShoppingBasketId).ToDictionary(x => x.Key, x => x.ToList());
            var pricingByBasket = new Dictionary<int, PricingResult>();

            foreach (var basket in baskets)
            {
                if (!itemGroups.TryGetValue(basket.ShoppingBasketId, out var basketItems) || basketItems.Count == 0)
                    continue;

                pricingByBasket[basket.ShoppingBasketId] = await _pricing.CalculateAsync(
                    new PricingRequest(
                        null,
                        basket.ShoppingBasketId,
                        basketItems.Select(i => new PricingRequestItem(i.ProductId, i.Quantity)).ToList(),
                        null,
                        null),
                    ct);
            }

            var result = baskets.Select(b =>
            {
                var total = pricingByBasket.TryGetValue(b.ShoppingBasketId, out var pricing)
                    ? pricing.GrandTotal
                    : 0m;

                var totalInRange =
                    (!b.MinTotalPriceIRR.HasValue || total >= b.MinTotalPriceIRR.Value) &&
                    (!b.MaxTotalPriceIRR.HasValue || total <= b.MaxTotalPriceIRR.Value);

                return new
                {
                    b.ShoppingBasketId,
                    b.Title,
                    b.Description,
                    b.BasketCategoryId,
                    b.Category,
                    b.Tier,
                    b.MinPersons,
                    b.MaxPersons,
                    b.SuggestedPersons,
                    b.IsDefault,
                    b.IsQuickExpire,
                    b.MinTotalPriceIRR,
                    b.MaxTotalPriceIRR,
                    b.ItemCount,
                    TotalPriceIRR = total,
                    TotalPriceInRange = totalInRange,
                    Pricing = pricing
                };
            });

            return Ok(result);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Get(int id, CancellationToken ct)
        {
            var now = DateTime.UtcNow;

            var basket = await _db.ShoppingBaskets.AsNoTracking()
                .Include(x => x.BasketCategory)
                .Include(x => x.Items)
                    .ThenInclude(i => i.Product)
                .FirstOrDefaultAsync(x =>
                    x.ShoppingBasketId == id &&
                    x.IsPublished &&
                    x.IsActive &&
                    x.BasketCategory.IsActive &&
                    x.Items.Any() &&
                    !x.Items.Any(i => !i.Product.IsActive) &&
                    (x.PublishFrom == null || x.PublishFrom <= now) &&
                    (x.PublishTo == null || x.PublishTo >= now), ct);

           if (basket == null)
            {
                return NotFound(new
                {
                    Code = "BASKET_NOT_FOUND",
                    Message = "سبد خرید یافت نشد."
                });
            }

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

                    var priceOutOfRange =
                        (i.MinAllowedUnitPriceIRR.HasValue && unitPrice < i.MinAllowedUnitPriceIRR.Value) ||
                        (i.MaxAllowedUnitPriceIRR.HasValue && unitPrice > i.MaxAllowedUnitPriceIRR.Value);

                    return new
                    {
                        i.ShoppingBasketItemId,
                        i.ProductId,
                        i.Product.SKU,
                        ProductNameFa = i.Product.NameFa,
                        ProductNameEn = i.Product.NameEn,
                        i.Product.IsQuickExpire,
                        i.Product.ShelfLifeDays,
                        i.Quantity,
                        i.SortOrder,
                        i.IsRequired,
                        i.AutoInclude,
                        i.Note,
                        UnitPriceIRR = unitPrice,
                        LineTotalIRR = lineTotal,
                        PriceOutOfRange = priceOutOfRange
                    };
                })
                .ToList();

            var totalInRange =
                (!basket.MinTotalPriceIRR.HasValue || pricing.GrandTotal >= basket.MinTotalPriceIRR.Value) &&
                (!basket.MaxTotalPriceIRR.HasValue || pricing.GrandTotal <= basket.MaxTotalPriceIRR.Value);

            return Ok(new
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
                basket.MinTotalPriceIRR,
                basket.MaxTotalPriceIRR,
                TotalPriceIRR = pricing.GrandTotal,
                TotalPriceInRange = totalInRange,
                Pricing = pricing,
                Items = items
            });
        }

        public record BasketPricingPreviewRequest(decimal? Latitude, decimal? Longitude, string? CouponCode);

        [HttpPost("{id:int}/pricing-preview")]
        public async Task<IActionResult> PricingPreview(int id, [FromBody] BasketPricingPreviewRequest request, CancellationToken ct)
        {
            var basket = await _db.ShoppingBaskets.AsNoTracking()
                .Include(x => x.Items)
                .FirstOrDefaultAsync(x =>
                    x.ShoppingBasketId == id &&
                    x.IsActive &&
                    x.IsPublished &&
                    x.Items.Any() &&
                    !x.Items.Any(i => !i.Product.IsActive), ct);

            if (basket is null)
                return NotFound();

            if (!basket.Items.Any())
                return BadRequest("Basket must contain at least one item");

            var quote = await _pricing.CreateQuoteAsync(
                new PricingRequest(
                    null,
                    basket.ShoppingBasketId,
                    basket.Items.Select(i => new PricingRequestItem(i.ProductId, i.Quantity)).ToList(),
                    request.Latitude,
                    request.Longitude,
                    request.CouponCode),
                ct);

            return Ok(new
            {
                QuoteId = quote.PricingQuoteId,
                quote.QuoteNumber,
                quote.Currency,
                quote.ItemsGrossAmount,
                quote.ItemDiscountAmount,
                quote.OrderDiscountAmount,
                quote.SubtotalAmount,
                quote.DeliveryFee,
                quote.DeliveryDiscountAmount,
                quote.ServiceFee,
                quote.TaxAmount,
                quote.RoundingAdjustment,
                quote.GrandTotal,
                quote.RuleSetVersion,
                quote.ValidUntilUtc,
                quote.IsApproximate,
                ApproximationReasons = string.IsNullOrWhiteSpace(quote.ApproximationReasonsJson)
                    ? Array.Empty<string>()
                    : System.Text.Json.JsonSerializer.Deserialize<string[]>(quote.ApproximationReasonsJson) ?? Array.Empty<string>(),
                Lines = quote.Lines.OrderBy(x => x.PricingQuoteLineId),
                Adjustments = quote.Adjustments.OrderBy(x => x.Priority)
            });
        }

        [HttpGet("default/list")]
        public async Task<IActionResult> DefaultBaskets(CancellationToken ct)
        {
            var now = DateTime.UtcNow;

            var baskets = await _db.ShoppingBaskets.AsNoTracking()
                .Include(x => x.BasketCategory)
                .Include(x => x.Items)
                .Where(x =>
                    x.IsPublished &&
                    x.IsActive &&
                    x.IsDefault &&
                    x.BasketCategory.IsActive &&
                    x.Items.Any() &&
                    !x.Items.Any(i => !i.Product.IsActive) &&
                    (x.PublishFrom == null || x.PublishFrom <= now) &&
                    (x.PublishTo == null || x.PublishTo >= now))
                .OrderBy(x => x.Tier)
                .ThenBy(x => x.Title)
                .Select(x => new
                {
                    x.ShoppingBasketId,
                    x.Title,
                    x.Description,
                    Category = x.BasketCategory.Name,
                    x.Tier,
                    x.SuggestedPersons,
                    x.IsQuickExpire,
                    ItemCount = x.Items.Count
                })
                .ToListAsync(ct);

            return Ok(baskets);
        }

        [HttpGet("quick-expire/list")]
        public async Task<IActionResult> QuickExpireBaskets(CancellationToken ct)
        {
            var now = DateTime.UtcNow;

            var baskets = await _db.ShoppingBaskets.AsNoTracking()
                .Include(x => x.BasketCategory)
                .Include(x => x.Items)
                .Where(x =>
                    x.IsPublished &&
                    x.IsActive &&
                    x.IsQuickExpire &&
                    x.BasketCategory.IsActive &&
                    x.Items.Any() &&
                    !x.Items.Any(i => !i.Product.IsActive) &&
                    (x.PublishFrom == null || x.PublishFrom <= now) &&
                    (x.PublishTo == null || x.PublishTo >= now))
                .OrderBy(x => x.Title)
                .Select(x => new
                {
                    x.ShoppingBasketId,
                    x.Title,
                    x.Description,
                    Category = x.BasketCategory.Name,
                    x.Tier,
                    x.SuggestedPersons,
                    ItemCount = x.Items.Count
                })
                .ToListAsync(ct);

            return Ok(baskets);
        }
    }
}
