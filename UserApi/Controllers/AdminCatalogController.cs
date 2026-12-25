using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Data;
using UserApi.Core.Models;
using UserApi.Services.Cache;
using System.Text.Json;

namespace UserApi.Controllers
{
    /// <summary>
    /// Fulfillment / Backoffice catalog management.
    /// Operator can CRUD catalog entities that Products depend on.
    /// </summary>
    [ApiController]
    [Route("api/admin/catalog")]
    [Authorize(Roles = "Admin,Operator")]
    public class AdminCatalogController : ControllerBase
    {
        private static readonly JsonSerializerOptions CacheJsonOptions = new(JsonSerializerDefaults.Web);
        private readonly ApiDbContext _db;
        private readonly ICacheService _cache;
        private readonly CacheInvalidationService _invalidation;
        public AdminCatalogController(ApiDbContext db, ICacheService cache, CacheInvalidationService invalidation)
        {
            _db = db;
            _cache = cache;
            _invalidation = invalidation;
        }

        // -------------------- Lookups for operator UI --------------------
        [HttpGet("lookups")]
        public async Task<IActionResult> GetLookups(CancellationToken ct)
        {
            var version = await _invalidation.GetVersionAsync(CacheKeys.AdminCatalogLookupsVersion, ct);
            var key = CacheKeys.AdminCatalogLookups(version);
            var cached = await _cache.GetAsync<System.Text.Json.JsonElement?>(key, ct);
            if (cached.HasValue) return Ok(cached.Value);

            var categories = await _db.Categories
                .AsNoTracking()
                .OrderBy(x => x.ParentCategoryId).ThenBy(x => x.Name)
                .Select(x => new { x.CategoryId, x.ParentCategoryId, x.Name, x.Name_fa, x.IconName, x.Description })
                .ToListAsync(ct);

            var brands = await _db.Brands.AsNoTracking().OrderBy(x => x.Name)
                .Select(x => new { x.BrandId,x.Name_fa, x.Name, x.Country, x.IsPremium })
                .ToListAsync(ct);

            var units = await _db.Units.AsNoTracking().OrderBy(x => x.Name)
                .Select(x => new { x.UnitId,x.Name_fa, x.Name, x.Symbol })
                .ToListAsync(ct);

            var suppliers = await _db.Suppliers.AsNoTracking().OrderBy(x => x.Name)
                .Select(x => new { x.SupplierId, x.Name, x.Phone, x.City, x.Address, x.IsImporter })
                .ToListAsync(ct);

            var stores = await _db.Stores.AsNoTracking().OrderBy(x => x.Name)
                .Select(x => new { x.StoreId, x.Name, x.Area, x.Address })
                .ToListAsync(ct);

            var priceLists = await _db.PriceLists.AsNoTracking().OrderBy(x => x.Name)
                .Select(x => new { x.PriceListId, x.Name, x.Currency, x.IsActive })
                .ToListAsync(ct);

            var response = new
            {
                categories,
                brands,
                units,
                suppliers,
                stores,
                priceLists
            };
            await _cache.SetAsync(
                key,
                JsonSerializer.SerializeToElement(response, CacheJsonOptions),
                CacheTtls.AdminCatalogLookups,
                ct);
            return Ok(response);
        }


        // -------------------- PriceLists --------------------
        [HttpGet("pricelists")]
        [ProducesResponseType(typeof(IReadOnlyList<PriceListItemDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> PriceLists(CancellationToken ct)
            => Ok(await _db.PriceLists.AsNoTracking()
                .OrderBy(x => x.Name)
                .Select(x => new PriceListItemDto(
                    x.PriceListId,
                    x.Name,
                    x.Currency,
                    x.IsActive,
                    x.Priority,
                    x.Version,
                    x.ValidFromUtc,
                    x.ValidToUtc))
                .ToListAsync(ct));

        [HttpGet("pricelists/{id:int}")]
        [ProducesResponseType(typeof(PriceListDetailDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> PriceList(int id, CancellationToken ct)
        {
            var result = await _db.PriceLists.AsNoTracking()
                .Where(x => x.PriceListId == id)
                .Select(x => new PriceListDetailDto(
                    x.PriceListId,
                    x.Name,
                    x.Currency,
                    x.IsActive,
                    x.Priority,
                    x.Version,
                    x.ValidFromUtc,
                    x.ValidToUtc))
                .SingleOrDefaultAsync(ct);
            return result is null ? NotFound() : Ok(result);
        }

        public record CreatePriceListDto(string Name, string? Currency, bool IsActive);
        public record UpdatePriceListDto(string Name, string? Currency, bool IsActive);
        public record PriceListItemDto(
            int PriceListId,
            string Name,
            string Currency,
            bool IsActive,
            int Priority,
            int Version,
            DateTime? ValidFromUtc,
            DateTime? ValidToUtc);
        public record PriceListDetailDto(
            int PriceListId,
            string Name,
            string Currency,
            bool IsActive,
            int Priority,
            int Version,
            DateTime? ValidFromUtc,
            DateTime? ValidToUtc);

        [HttpPost("pricelists")]
        [ProducesResponseType(typeof(PriceListDetailDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> CreatePriceList([FromBody] CreatePriceListDto dto, CancellationToken ct)
        {
            var name = (dto.Name ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name)) return BadRequest("Name is required");
            if (await _db.PriceLists.AnyAsync(x => x.Name == name, ct)) return BadRequest("PriceList name already exists");

            var entity = new PriceList { Name = name, Currency = string.IsNullOrWhiteSpace(dto.Currency) ? "IRR" : dto.Currency.Trim(), IsActive = dto.IsActive };
            _db.PriceLists.Add(entity);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateAdminCatalogAsync(ct);
            return Ok(ToResponse(entity));
        }

        [HttpPut("pricelists/{id:int}")]
        [ProducesResponseType(typeof(PriceListDetailDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> UpdatePriceList(int id, [FromBody] UpdatePriceListDto dto, CancellationToken ct)
        {
            var entity = await _db.PriceLists.FirstOrDefaultAsync(x => x.PriceListId == id, ct);
            if (entity == null) return NotFound();

            var name = (dto.Name ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name)) return BadRequest("Name is required");
            if (await _db.PriceLists.AnyAsync(x => x.PriceListId != id && x.Name == name, ct)) return BadRequest("PriceList name already exists");

            entity.Name = name;
            entity.Currency = string.IsNullOrWhiteSpace(dto.Currency) ? entity.Currency : dto.Currency.Trim();
            entity.IsActive = dto.IsActive;
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateAdminCatalogAsync(ct);
            return Ok(ToResponse(entity));
        }

        [HttpDelete("pricelists/{id:int}")]
        public async Task<IActionResult> DeletePriceList(int id, CancellationToken ct)
        {
            if (await _db.ProductPrices.AnyAsync(p => p.PriceListId == id, ct))
                return BadRequest("PriceList is in use by product prices");

            var entity = await _db.PriceLists.FirstOrDefaultAsync(x => x.PriceListId == id, ct);
            if (entity == null) return NotFound();

            _db.PriceLists.Remove(entity);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateAdminCatalogAsync(ct);
            return Ok();
        }

        private static PriceListDetailDto ToResponse(PriceList entity) =>
            new(
                entity.PriceListId,
                entity.Name,
                entity.Currency,
                entity.IsActive,
                entity.Priority,
                entity.Version,
                entity.ValidFromUtc,
                entity.ValidToUtc);
    }
}
