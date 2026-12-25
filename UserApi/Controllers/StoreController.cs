using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Models;
using UserApi.Data;
using UserApi.Services.Cache;

namespace UserApi.Controllers
{
    [ApiController]
    [Route("api")]
    [Authorize(Roles = "Admin,Operator")]
    public class StoreController : ControllerBase
    {

        private readonly ApiDbContext _db;
        private readonly CacheInvalidationService _invalidation;
        public StoreController(ApiDbContext db, CacheInvalidationService invalidation)
        {
            _db = db;
            _invalidation = invalidation;
        }
        [HttpGet("stores")]
        [ProducesResponseType(typeof(IReadOnlyList<StoreListItemDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Stores(CancellationToken ct)
            => Ok(await _db.Stores.AsNoTracking()
                .OrderBy(x => x.Name)
                .Select(x => new StoreListItemDto(x.StoreId, x.Name, x.Name_fa, x.Area, x.Address))
                .ToListAsync(ct));

        [HttpGet("stores/{id:int}")]
        [ProducesResponseType(typeof(StoreDetailDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Store(int id, CancellationToken ct)
        {
            var result = await _db.Stores.AsNoTracking()
                .Where(x => x.StoreId == id)
                .Select(x => new StoreDetailDto(x.StoreId, x.Name, x.Name_fa, x.Area, x.Address))
                .SingleOrDefaultAsync(ct);
            return result is null ? NotFound() : Ok(result);
        }

        public record CreateStoreDto(string Name, string Name_fa, string? Area, string? Address);
        public record UpdateStoreDto(string Name, string Name_fa, string? Area, string? Address);
        public record StoreListItemDto(int StoreId, string Name, string Name_fa, string? Area, string? Address);
        public record StoreDetailDto(int StoreId, string Name, string Name_fa, string? Area, string? Address);

        [HttpPost("stores")]
        [ProducesResponseType(typeof(StoreDetailDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> CreateStore([FromBody] CreateStoreDto dto, CancellationToken ct)
        {
            var name = (dto.Name ?? "").Trim();
            var name_fa = (dto.Name_fa ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(name_fa)) return BadRequest("Name is required");

            var entity = new Store { Name = name, Name_fa = name_fa, Area = dto.Area?.Trim(), Address = dto.Address?.Trim() };
            _db.Stores.Add(entity);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateAdminCatalogAsync(ct);
            return Ok(ToResponse(entity));
        }

        [HttpPut("stores/{id:int}")]
        [ProducesResponseType(typeof(StoreDetailDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> UpdateStore(int id, [FromBody] UpdateStoreDto dto, CancellationToken ct)
        {
            var entity = await _db.Stores.FirstOrDefaultAsync(x => x.StoreId == id, ct);
            if (entity == null) return NotFound();

            var name = (dto.Name ?? "").Trim();
            var name_fa = (dto.Name_fa ?? "").Trim();

            if (string.IsNullOrWhiteSpace(name)) return BadRequest("Name is required");

            entity.Name = name;
            entity.Name_fa = name_fa;
            entity.Area = dto.Area?.Trim();
            entity.Address = dto.Address?.Trim();
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateAdminCatalogAsync(ct);
            return Ok(ToResponse(entity));
        }

        [HttpDelete("stores/{id:int}")]
        public async Task<IActionResult> DeleteStore(int id, CancellationToken ct)
        {
            if (await _db.InventoryLots.AnyAsync(l => l.StoreId == id, ct))
                return BadRequest("Store is in use by inventory lots");

            var entity = await _db.Stores.FirstOrDefaultAsync(x => x.StoreId == id, ct);
            if (entity == null) return NotFound();

            _db.Stores.Remove(entity);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateAdminCatalogAsync(ct);
            return Ok();
        }

        private static StoreDetailDto ToResponse(Store entity) =>
            new(entity.StoreId, entity.Name, entity.Name_fa, entity.Area, entity.Address);
    }
}
