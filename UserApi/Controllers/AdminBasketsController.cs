using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UserApi.Core.Interfaces.Pricing;
using UserApi.Core.Models;
using UserApi.Core.Models.Enums;
using UserApi.Core.Models.Pricing;
using UserApi.Data;
using UserApi.Services.Cache;

namespace UserApi.Controllers
{
    [ApiController]
    [Route("api/admin/baskets")]
    [Authorize(Roles = "Admin,Operator")]
    public class AdminBasketsController : ControllerBase
    {
        private const decimal MaxBasketItemQuantity = 999_999_999_999_999.999m;
        private readonly ApiDbContext _db;
        private readonly CacheInvalidationService _invalidation;
        private readonly IPricingEngine _pricing;
        public AdminBasketsController(ApiDbContext db, CacheInvalidationService invalidation, IPricingEngine pricing)
        {
            _db = db;
            _invalidation = invalidation;
            _pricing = pricing;
        }

        // ==================== DTOs ====================

        public class CreateBasketCategoryDto
        {
            public string Name { get; set; } = null!;
            public string? Description { get; set; }
            public int SortOrder { get; set; }
        }

        public class UpdateBasketCategoryDto
        {
            public string Name { get; set; } = null!;
            public string? Description { get; set; }
            public int SortOrder { get; set; }
            public bool IsActive { get; set; }
        }

        public class CreateBasketDto
        {
            public string Title { get; set; } = null!;
            public string? Description { get; set; }
            public int BasketCategoryId { get; set; }
            public BasketTier Tier { get; set; }
            public int MinPersons { get; set; }
            public int MaxPersons { get; set; }
            public int? SuggestedPersons { get; set; }
            public bool IsDefault { get; set; }
            public bool IsQuickExpire { get; set; }
            public long? MinTotalPriceIRR { get; set; }
            public long? MaxTotalPriceIRR { get; set; }
            public DateTime? PublishFrom { get; set; }
            public DateTime? PublishTo { get; set; }
            public bool IsPublished { get; set; }
            public List<CreateBasketItemDto> Items { get; set; } = new();
        }

        public class UpdateBasketDto
        {
            public string Title { get; set; } = null!;
            public string? Description { get; set; }
            public int BasketCategoryId { get; set; }
            public BasketTier Tier { get; set; }
            public int MinPersons { get; set; }
            public int MaxPersons { get; set; }
            public int? SuggestedPersons { get; set; }
            public bool IsDefault { get; set; }
            public bool IsQuickExpire { get; set; }
            public long? MinTotalPriceIRR { get; set; }
            public long? MaxTotalPriceIRR { get; set; }
            public DateTime? PublishFrom { get; set; }
            public DateTime? PublishTo { get; set; }
            public bool IsPublished { get; set; }
            public bool IsActive { get; set; }
        }

        public class CreateBasketItemDto
        {
            public int ProductId { get; set; }
            public decimal Quantity { get; set; }
            public int SortOrder { get; set; }
            public bool IsRequired { get; set; } = true;
            public bool AutoInclude { get; set; } = true;
            public long? MinAllowedUnitPriceIRR { get; set; }
            public long? MaxAllowedUnitPriceIRR { get; set; }
            public string? Note { get; set; }
        }

        public class UpdateBasketItemDto
        {
            public decimal Quantity { get; set; }
            public int SortOrder { get; set; }
            public bool IsRequired { get; set; }
            public bool AutoInclude { get; set; }
            public long? MinAllowedUnitPriceIRR { get; set; }
            public long? MaxAllowedUnitPriceIRR { get; set; }
            public string? Note { get; set; }
        }

        public record SetPublishDto(bool IsPublished);
        public record SetActiveBasketDto(bool IsActive);

        // ==================== Categories ====================

        [HttpGet("categories")]
        public async Task<IActionResult> ListCategories(CancellationToken ct)
        {
            var items = await _db.BasketCategories.AsNoTracking()
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .Select(x => new
                {
                    x.BasketCategoryId,
                    x.Name,
                    x.Description,
                    x.IsActive,
                    x.SortOrder
                })
                .ToListAsync(ct);

            return Ok(items);
        }

        [HttpGet("categories/{id:int}")]
        public async Task<IActionResult> GetCategory(int id, CancellationToken ct)
        {
            var item = await _db.BasketCategories.AsNoTracking()
                .Where(x => x.BasketCategoryId == id)
                .Select(x => new
                {
                    x.BasketCategoryId,
                    x.Name,
                    x.Description,
                    x.IsActive,
                    x.SortOrder
                })
                .FirstOrDefaultAsync(ct);

            if (item == null) return NotFound();
            return Ok(item);
        }

        [HttpPost("categories")]
        public async Task<IActionResult> CreateCategory([FromBody] CreateBasketCategoryDto dto, CancellationToken ct)
        {
            dto.Name = (dto.Name ?? "").Trim();
            dto.Description = dto.Description?.Trim();

            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest("Name is required");

            if (await _db.BasketCategories.AnyAsync(x => x.Name == dto.Name, ct))
                return BadRequest("Category name already exists");

            var entity = new BasketCategory
            {
                Name = dto.Name,
                Description = dto.Description,
                SortOrder = dto.SortOrder,
                IsActive = true
            };

            _db.BasketCategories.Add(entity);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateBasketListsAsync(ct);

            return Ok(new { entity.BasketCategoryId });
        }

        [HttpPut("categories/{id:int}")]
        public async Task<IActionResult> UpdateCategory(int id, [FromBody] UpdateBasketCategoryDto dto, CancellationToken ct)
        {
            var entity = await _db.BasketCategories.FirstOrDefaultAsync(x => x.BasketCategoryId == id, ct);
            if (entity == null) return NotFound();

            dto.Name = (dto.Name ?? "").Trim();
            dto.Description = dto.Description?.Trim();

            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest("Name is required");

            if (await _db.BasketCategories.AnyAsync(x => x.BasketCategoryId != id && x.Name == dto.Name, ct))
                return BadRequest("Category name already exists");

            entity.Name = dto.Name;
            entity.Description = dto.Description;
            entity.SortOrder = dto.SortOrder;
            entity.IsActive = dto.IsActive;

            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateBasketListsAsync(ct);
            return Ok();
        }

        [HttpDelete("categories/{id:int}")]
        public async Task<IActionResult> DeleteCategory(int id, CancellationToken ct)
        {
            var entity = await _db.BasketCategories
                .Include(x => x.Baskets)
                .FirstOrDefaultAsync(x => x.BasketCategoryId == id, ct);

            if (entity == null) return NotFound();

            if (entity.Baskets.Any())
                return BadRequest("This category has baskets and cannot be deleted");

            _db.BasketCategories.Remove(entity);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateBasketListsAsync(ct);
            return Ok();
        }

        // ==================== Baskets ====================

        [HttpGet]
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
            var query = _db.ShoppingBaskets.AsNoTracking()
                .Include(x => x.BasketCategory)
                .Include(x => x.Items)
                .OrderByDescending(x => x.ShoppingBasketId)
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
                    ItemCount = x.Items.Count
                })
                .ToListAsync(ct);

            return Ok(baskets);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Get(int id, CancellationToken ct)
        {
            var basket = await _db.ShoppingBaskets.AsNoTracking()
                .Include(x => x.BasketCategory)
                .Include(x => x.Items)
                    .ThenInclude(i => i.Product)
                .FirstOrDefaultAsync(x => x.ShoppingBasketId == id, ct);

            if (basket == null) return NotFound();

            PricingResult? pricing = null;
            var lineMap = new Dictionary<int, PricingLineResult>();
            if (basket.Items.Any())
            {
                pricing = await _pricing.CalculateAsync(
                    new PricingRequest(
                        null,
                        basket.ShoppingBasketId,
                        basket.Items.Select(i => new PricingRequestItem(i.ProductId, i.Quantity)).ToList(),
                        null,
                        null),
                    ct);
                lineMap = pricing.Lines.ToDictionary(x => x.ProductId);
            }

            var items = basket.Items
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.ShoppingBasketItemId)
                .Select(i =>
                {
                    var hasLine = lineMap.TryGetValue(i.ProductId, out var line);
                    var unitPrice = hasLine ? line!.EffectiveUnitPrice : 0m;
                    var lineTotal = hasLine ? line!.NetAmount : 0m;

                    var outOfRange =
                        (i.MinAllowedUnitPriceIRR.HasValue && unitPrice < i.MinAllowedUnitPriceIRR.Value) ||
                        (i.MaxAllowedUnitPriceIRR.HasValue && unitPrice > i.MaxAllowedUnitPriceIRR.Value);

                    return new
                    {
                        i.ShoppingBasketItemId,
                        i.ProductId,
                        ProductName = i.Product.NameFa,
                        i.Product.SKU,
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

            var total = pricing?.GrandTotal ?? 0m;
            var totalInRange =
                (!basket.MinTotalPriceIRR.HasValue || total >= basket.MinTotalPriceIRR.Value) &&
                (!basket.MaxTotalPriceIRR.HasValue || total <= basket.MaxTotalPriceIRR.Value);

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
                basket.IsPublished,
                basket.IsActive,
                basket.MinTotalPriceIRR,
                basket.MaxTotalPriceIRR,
                basket.PublishFrom,
                basket.PublishTo,
                basket.CreatedAt,
                basket.UpdatedAt,
                TotalPriceIRR = total,
                TotalPriceInRange = totalInRange,
                Pricing = pricing,
                Items = items
            });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateBasketDto dto, CancellationToken ct)
        {
            dto.Title = (dto.Title ?? "").Trim();
            dto.Description = dto.Description?.Trim();

            if (string.IsNullOrWhiteSpace(dto.Title))
                return BadRequest("Title is required");

            if (dto.MinPersons < 1)
                return BadRequest("MinPersons must be >= 1");

            if (dto.MaxPersons < dto.MinPersons)
                return BadRequest("MaxPersons must be >= MinPersons");

            if (dto.SuggestedPersons.HasValue &&
                (dto.SuggestedPersons.Value < dto.MinPersons || dto.SuggestedPersons.Value > dto.MaxPersons))
                return BadRequest("SuggestedPersons must be within min/max persons");

            if (dto.MinTotalPriceIRR.HasValue && dto.MinTotalPriceIRR.Value < 0)
                return BadRequest("MinTotalPriceIRR must be >= 0");

            if (dto.MaxTotalPriceIRR.HasValue && dto.MaxTotalPriceIRR.Value < 0)
                return BadRequest("MaxTotalPriceIRR must be >= 0");

            if (dto.MinTotalPriceIRR.HasValue && dto.MaxTotalPriceIRR.HasValue &&
                dto.MaxTotalPriceIRR.Value < dto.MinTotalPriceIRR.Value)
                return BadRequest("MaxTotalPriceIRR must be >= MinTotalPriceIRR");

            if (dto.IsPublished && dto.Items.Count == 0)
                return BadRequest("Published basket must contain at least one item");

            if (!await _db.BasketCategories.AnyAsync(x => x.BasketCategoryId == dto.BasketCategoryId, ct))
                return BadRequest("BasketCategory not found");

            var productIds = dto.Items.Select(x => x.ProductId).Distinct().ToList();
            var productValidation = await ValidateActiveProductsAsync(productIds, ct);
            if (productValidation is not null)
                return productValidation;

            if (dto.Items.GroupBy(x => x.ProductId).Any(g => g.Count() > 1))
                return BadRequest("Duplicate ProductId in basket items is not allowed");

            foreach (var item in dto.Items)
            {
                var quantityValidation = ValidateQuantity(item.Quantity, $" for ProductId={item.ProductId}");
                if (quantityValidation is not null)
                    return quantityValidation;

                if (item.MinAllowedUnitPriceIRR.HasValue && item.MinAllowedUnitPriceIRR.Value < 0)
                    return BadRequest($"MinAllowedUnitPriceIRR must be >= 0 for ProductId={item.ProductId}");

                if (item.MaxAllowedUnitPriceIRR.HasValue && item.MaxAllowedUnitPriceIRR.Value < 0)
                    return BadRequest($"MaxAllowedUnitPriceIRR must be >= 0 for ProductId={item.ProductId}");

                if (item.MinAllowedUnitPriceIRR.HasValue && item.MaxAllowedUnitPriceIRR.HasValue &&
                    item.MaxAllowedUnitPriceIRR.Value < item.MinAllowedUnitPriceIRR.Value)
                    return BadRequest($"MaxAllowedUnitPriceIRR must be >= MinAllowedUnitPriceIRR for ProductId={item.ProductId}");
            }

            var entity = new ShoppingBasket
            {
                Title = dto.Title,
                Description = dto.Description,
                BasketCategoryId = dto.BasketCategoryId,
                Tier = dto.Tier,
                MinPersons = dto.MinPersons,
                MaxPersons = dto.MaxPersons,
                SuggestedPersons = dto.SuggestedPersons,
                IsDefault = dto.IsDefault,
                IsQuickExpire = dto.IsQuickExpire,
                IsPublished = dto.IsPublished,
                IsActive = true,
                MinTotalPriceIRR = dto.MinTotalPriceIRR,
                MaxTotalPriceIRR = dto.MaxTotalPriceIRR,
                PublishFrom = dto.PublishFrom,
                PublishTo = dto.PublishTo,
                CreatedAt = DateTime.UtcNow
            };

            foreach (var item in dto.Items)
            {
                entity.Items.Add(new ShoppingBasketItem
                {
                    ProductId = item.ProductId,
                    Quantity = item.Quantity,
                    SortOrder = item.SortOrder,
                    IsRequired = item.IsRequired,
                    AutoInclude = item.AutoInclude,
                    MinAllowedUnitPriceIRR = item.MinAllowedUnitPriceIRR,
                    MaxAllowedUnitPriceIRR = item.MaxAllowedUnitPriceIRR,
                    Note = string.IsNullOrWhiteSpace(item.Note) ? null : item.Note.Trim()
                });
            }

            _db.ShoppingBaskets.Add(entity);
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
            {
                return Conflict("Duplicate ProductId in basket items is not allowed");
            }
            await _invalidation.InvalidateBasketAsync(entity.ShoppingBasketId, ct);

            return Ok(new { entity.ShoppingBasketId });
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateBasketDto dto, CancellationToken ct)
        {
            var basket = await _db.ShoppingBaskets.FirstOrDefaultAsync(x => x.ShoppingBasketId == id, ct);
            if (basket == null) return NotFound();

            dto.Title = (dto.Title ?? "").Trim();
            dto.Description = dto.Description?.Trim();

            if (string.IsNullOrWhiteSpace(dto.Title))
                return BadRequest("Title is required");

            if (dto.MinPersons < 1)
                return BadRequest("MinPersons must be >= 1");

            if (dto.MaxPersons < dto.MinPersons)
                return BadRequest("MaxPersons must be >= MinPersons");

            if (dto.SuggestedPersons.HasValue &&
                (dto.SuggestedPersons.Value < dto.MinPersons || dto.SuggestedPersons.Value > dto.MaxPersons))
                return BadRequest("SuggestedPersons must be within min/max persons");

            if (!await _db.BasketCategories.AnyAsync(x => x.BasketCategoryId == dto.BasketCategoryId, ct))
                return BadRequest("BasketCategory not found");

            if (dto.MinTotalPriceIRR.HasValue && dto.MinTotalPriceIRR.Value < 0)
                return BadRequest("MinTotalPriceIRR must be >= 0");

            if (dto.MaxTotalPriceIRR.HasValue && dto.MaxTotalPriceIRR.Value < 0)
                return BadRequest("MaxTotalPriceIRR must be >= 0");

            if (dto.MinTotalPriceIRR.HasValue && dto.MaxTotalPriceIRR.HasValue &&
                dto.MaxTotalPriceIRR.Value < dto.MinTotalPriceIRR.Value)
                return BadRequest("MaxTotalPriceIRR must be >= MinTotalPriceIRR");

            if (dto.IsPublished)
            {
                var existingProductIds = await _db.shoppingBasketItems.AsNoTracking()
                    .Where(x => x.ShoppingBasketId == id)
                    .Select(x => x.ProductId)
                    .ToListAsync(ct);

                if (existingProductIds.Count == 0)
                    return BadRequest("Published basket must contain at least one item");

                var productValidation = await ValidateActiveProductsAsync(existingProductIds.Distinct().ToList(), ct);
                if (productValidation is not null)
                    return productValidation;
            }

            basket.Title = dto.Title;
            basket.Description = dto.Description;
            basket.BasketCategoryId = dto.BasketCategoryId;
            basket.Tier = dto.Tier;
            basket.MinPersons = dto.MinPersons;
            basket.MaxPersons = dto.MaxPersons;
            basket.SuggestedPersons = dto.SuggestedPersons;
            basket.IsDefault = dto.IsDefault;
            basket.IsQuickExpire = dto.IsQuickExpire;
            basket.IsPublished = dto.IsPublished;
            basket.IsActive = dto.IsActive;
            basket.MinTotalPriceIRR = dto.MinTotalPriceIRR;
            basket.MaxTotalPriceIRR = dto.MaxTotalPriceIRR;
            basket.PublishFrom = dto.PublishFrom;
            basket.PublishTo = dto.PublishTo;
            basket.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateBasketAsync(id, ct);
            return Ok();
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            var basket = await _db.ShoppingBaskets.FirstOrDefaultAsync(x => x.ShoppingBasketId == id, ct);
            if (basket == null) return NotFound();

            _db.ShoppingBaskets.Remove(basket);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateBasketAsync(id, ct);
            return Ok();
        }

        [HttpPatch("{id:int}/publish")]
        public async Task<IActionResult> SetPublish(int id, [FromBody] SetPublishDto dto, CancellationToken ct)
        {
            var basket = await _db.ShoppingBaskets.FirstOrDefaultAsync(x => x.ShoppingBasketId == id, ct);
            if (basket == null) return NotFound();

            if (dto.IsPublished)
            {
                var existingProductIds = await _db.shoppingBasketItems.AsNoTracking()
                    .Where(x => x.ShoppingBasketId == id)
                    .Select(x => x.ProductId)
                    .ToListAsync(ct);

                if (existingProductIds.Count == 0)
                    return BadRequest("Published basket must contain at least one item");

                var productValidation = await ValidateActiveProductsAsync(existingProductIds.Distinct().ToList(), ct);
                if (productValidation is not null)
                    return productValidation;
            }

            basket.IsPublished = dto.IsPublished;
            basket.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateBasketAsync(id, ct);
            return Ok();
        }

        [HttpPatch("{id:int}/active")]
        public async Task<IActionResult> SetActive(int id, [FromBody] SetActiveBasketDto dto, CancellationToken ct)
        {
            var basket = await _db.ShoppingBaskets.FirstOrDefaultAsync(x => x.ShoppingBasketId == id, ct);
            if (basket == null) return NotFound();

            basket.IsActive = dto.IsActive;
            basket.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateBasketAsync(id, ct);
            return Ok();
        }

        // ==================== Basket Items ====================

        [HttpPost("{id:int}/items")]
        public async Task<IActionResult> AddItem(int id, [FromBody] CreateBasketItemDto dto, CancellationToken ct)
        {
            var basket = await _db.ShoppingBaskets
                .Include(x => x.Items)
                .FirstOrDefaultAsync(x => x.ShoppingBasketId == id, ct);

            if (basket == null) return NotFound();

            if (basket.IsPublished)
                return BadRequest("Published basket items cannot be changed");

            var productValidation = await ValidateActiveProductsAsync([dto.ProductId], ct);
            if (productValidation is not null)
                return productValidation;

            var quantityValidation = ValidateQuantity(dto.Quantity);
            if (quantityValidation is not null)
                return quantityValidation;

            if (basket.Items.Any(x => x.ProductId == dto.ProductId))
                return BadRequest("This product already exists in basket");

            if (dto.MinAllowedUnitPriceIRR.HasValue && dto.MinAllowedUnitPriceIRR.Value < 0)
                return BadRequest("MinAllowedUnitPriceIRR must be >= 0");

            if (dto.MaxAllowedUnitPriceIRR.HasValue && dto.MaxAllowedUnitPriceIRR.Value < 0)
                return BadRequest("MaxAllowedUnitPriceIRR must be >= 0");

            if (dto.MinAllowedUnitPriceIRR.HasValue && dto.MaxAllowedUnitPriceIRR.HasValue &&
                dto.MaxAllowedUnitPriceIRR.Value < dto.MinAllowedUnitPriceIRR.Value)
                return BadRequest("MaxAllowedUnitPriceIRR must be >= MinAllowedUnitPriceIRR");

            var item = new ShoppingBasketItem
            {
                ShoppingBasketId = id,
                ProductId = dto.ProductId,
                Quantity = dto.Quantity,
                SortOrder = dto.SortOrder,
                IsRequired = dto.IsRequired,
                AutoInclude = dto.AutoInclude,
                MinAllowedUnitPriceIRR = dto.MinAllowedUnitPriceIRR,
                MaxAllowedUnitPriceIRR = dto.MaxAllowedUnitPriceIRR,
                Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim()
            };

            _db.shoppingBasketItems.Add(item);
            basket.UpdatedAt = DateTime.UtcNow;

            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
            {
                return Conflict("This product already exists in basket");
            }
            await _invalidation.InvalidateBasketAsync(id, ct);
            return Ok(new { item.ShoppingBasketItemId });
        }

        [HttpPut("{id:int}/items/{itemId:int}")]
        public async Task<IActionResult> UpdateItem(int id, int itemId, [FromBody] UpdateBasketItemDto dto, CancellationToken ct)
        {
            var item = await _db.shoppingBasketItems
                .FirstOrDefaultAsync(x => x.ShoppingBasketId == id && x.ShoppingBasketItemId == itemId, ct);

            if (item == null) return NotFound();

            var basketForMutation = await _db.ShoppingBaskets.AsNoTracking()
                .FirstOrDefaultAsync(x => x.ShoppingBasketId == id, ct);
            if (basketForMutation?.IsPublished == true)
                return BadRequest("Published basket items cannot be changed");

            var quantityValidation = ValidateQuantity(dto.Quantity);
            if (quantityValidation is not null)
                return quantityValidation;

            if (dto.MinAllowedUnitPriceIRR.HasValue && dto.MinAllowedUnitPriceIRR.Value < 0)
                return BadRequest("MinAllowedUnitPriceIRR must be >= 0");

            if (dto.MaxAllowedUnitPriceIRR.HasValue && dto.MaxAllowedUnitPriceIRR.Value < 0)
                return BadRequest("MaxAllowedUnitPriceIRR must be >= 0");

            if (dto.MinAllowedUnitPriceIRR.HasValue && dto.MaxAllowedUnitPriceIRR.HasValue &&
                dto.MaxAllowedUnitPriceIRR.Value < dto.MinAllowedUnitPriceIRR.Value)
                return BadRequest("MaxAllowedUnitPriceIRR must be >= MinAllowedUnitPriceIRR");

            item.Quantity = dto.Quantity;
            item.SortOrder = dto.SortOrder;
            item.IsRequired = dto.IsRequired;
            item.AutoInclude = dto.AutoInclude;
            item.MinAllowedUnitPriceIRR = dto.MinAllowedUnitPriceIRR;
            item.MaxAllowedUnitPriceIRR = dto.MaxAllowedUnitPriceIRR;
            item.Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();

            var basket = await _db.ShoppingBaskets.FirstOrDefaultAsync(x => x.ShoppingBasketId == id, ct);
            if (basket != null) basket.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateBasketAsync(id, ct);
            return Ok();
        }

        [HttpDelete("{id:int}/items/{itemId:int}")]
        public async Task<IActionResult> RemoveItem(int id, int itemId, CancellationToken ct)
        {
            var item = await _db.shoppingBasketItems
                .FirstOrDefaultAsync(x => x.ShoppingBasketId == id && x.ShoppingBasketItemId == itemId, ct);

            if (item == null) return NotFound();

            var basket = await _db.ShoppingBaskets.FirstOrDefaultAsync(x => x.ShoppingBasketId == id, ct);
            if (basket?.IsPublished == true)
            {
                return BadRequest("Published basket items cannot be changed");
            }

            _db.shoppingBasketItems.Remove(item);

            if (basket != null) basket.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateBasketAsync(id, ct);
            return Ok();
        }

        private async Task<IActionResult?> ValidateActiveProductsAsync(IReadOnlyCollection<int> productIds, CancellationToken ct)
        {
            if (productIds.Count == 0)
                return null;

            var products = await _db.Products.AsNoTracking()
                .Where(x => productIds.Contains(x.ProductId))
                .Select(x => new { x.ProductId, x.IsActive })
                .ToListAsync(ct);

            if (products.Count != productIds.Count)
                return BadRequest("One or more ProductId values are invalid");

            if (products.Any(x => !x.IsActive))
                return BadRequest("One or more ProductId values are inactive");

            return null;
        }

        private static IActionResult? ValidateQuantity(decimal quantity, string suffix = "")
        {
            if (quantity <= 0)
                return new BadRequestObjectResult($"Quantity must be > 0{suffix}");

            if (quantity > MaxBasketItemQuantity)
                return new BadRequestObjectResult($"Quantity exceeds database precision{suffix}");

            if (decimal.Round(quantity, 3) != quantity)
                return new BadRequestObjectResult($"Quantity precision must be 3 decimal places or fewer{suffix}");

            return null;
        }

        private static bool IsUniqueConstraintViolation(DbUpdateException ex) =>
            ex.InnerException is PostgresException postgres &&
            postgres.SqlState == PostgresErrorCodes.UniqueViolation;
    }
}
