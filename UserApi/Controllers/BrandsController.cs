using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Data;
using UserApi.Core.Models;
using UserApi.Services.Cache;

namespace UserApi.Controllers
{
    [ApiController]
    [Route("api")]
    [Authorize(Roles = "Admin,Operator")]
    public class BrandController : ControllerBase
    {
        private readonly ApiDbContext _db;
        private readonly CacheInvalidationService _invalidation;
        public BrandController(ApiDbContext db, CacheInvalidationService invalidation)
        {
            _db = db;
            _invalidation = invalidation;
        }

        [HttpGet("brands")]
        [ProducesResponseType(typeof(IReadOnlyList<BrandListItemDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Brands(CancellationToken ct)
            => Ok(await _db.Brands.AsNoTracking()
                .OrderBy(x => x.Name)
                .Select(x => new BrandListItemDto(
                    x.BrandId,
                    x.Name,
                    x.Name_fa,
                    x.Country,
                    x.IsPremium,
                    x.Description))
                .ToListAsync(ct));

        [HttpGet("brands/{id:int}")]
        [ProducesResponseType(typeof(BrandDetailDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Brand(int id, CancellationToken ct)
        {
            var result = await _db.Brands.AsNoTracking()
                .Where(x => x.BrandId == id)
                .Select(x => new BrandDetailDto(
                    x.BrandId,
                    x.Name,
                    x.Name_fa,
                    x.Country,
                    x.IsPremium,
                    x.Description))
                .SingleOrDefaultAsync(ct);
            return result is null ? NotFound() : Ok(result);
        }

        public record CreateBrandDto(string Name, string Name_fa, string? Country, bool IsPremium, string? Description);
        public record UpdateBrandDto(string Name, string Name_fa, string? Country, bool IsPremium, string? Description);
        public record BrandListItemDto(int BrandId, string Name, string Name_fa, string? Country, bool IsPremium, string? Description);
        public record BrandDetailDto(int BrandId, string Name, string Name_fa, string? Country, bool IsPremium, string? Description);

        [HttpPost("brands")]
        [ProducesResponseType(typeof(BrandDetailDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> CreateBrand([FromBody] CreateBrandDto dto, CancellationToken ct)
        {
            var name = (dto.Name ?? "").Trim();
            var name_fa = (dto.Name_fa ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name)) return BadRequest("Name is required");
            if (string.IsNullOrWhiteSpace(name_fa)) return BadRequest("Name_fa is required");
            if (await _db.Brands.AnyAsync(x => x.Name == name, ct)) return BadRequest("Brand name already exists");
            if (await _db.Brands.AnyAsync(x => x.Name_fa == name_fa, ct)) return BadRequest("Brand name already exists");

            var entity = new Brand { Name = name,Name_fa = name_fa, Country = dto.Country?.Trim(), IsPremium = dto.IsPremium, Description = dto.Description };
            _db.Brands.Add(entity);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateAdminCatalogAsync(ct);
            await _invalidation.InvalidateProductListsAsync(ct);
            return Ok(ToResponse(entity));
        }

        [HttpPut("brands/{id:int}")]
        [ProducesResponseType(typeof(BrandDetailDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> UpdateBrand(int id, [FromBody] UpdateBrandDto dto, CancellationToken ct)
        {
            var entity = await _db.Brands.FirstOrDefaultAsync(x => x.BrandId == id, ct);
            if (entity == null) return NotFound();

            var name = (dto.Name ?? "").Trim();
            var name_fa = (dto.Name_fa ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name)) return BadRequest("Name is required");
            if (string.IsNullOrWhiteSpace(name_fa)) return BadRequest("Name_fa is required");
            if (await _db.Brands.AnyAsync(x => x.BrandId != id && x.Name == name, ct)) return BadRequest("Brand name already exists");
            if (await _db.Brands.AnyAsync(x => x.BrandId != id && x.Name_fa == name_fa, ct)) return BadRequest("Brand name already exists");

            entity.Name = name;
            entity.Name_fa = name_fa;
            entity.Country = dto.Country?.Trim();
            entity.IsPremium = dto.IsPremium;
            entity.Description = dto.Description?.Trim();
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateAdminCatalogAsync(ct);
            await _invalidation.InvalidateProductListsAsync(ct);
            return Ok(ToResponse(entity));
        }

        [HttpDelete("brands/{id:int}")]
        public async Task<IActionResult> DeleteBrand(int id, CancellationToken ct)
        {
            if (await _db.Products.AnyAsync(p => p.BrandId == id, ct))
                return BadRequest("Brand is in use by products");

            var entity = await _db.Brands.FirstOrDefaultAsync(x => x.BrandId == id, ct);
            if (entity == null) return NotFound();

            _db.Brands.Remove(entity);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateAdminCatalogAsync(ct);
            await _invalidation.InvalidateProductListsAsync(ct);
            return Ok();
        }

        private static BrandDetailDto ToResponse(Brand entity) =>
            new(entity.BrandId, entity.Name, entity.Name_fa, entity.Country, entity.IsPremium, entity.Description);
    }
}
