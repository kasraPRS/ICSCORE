
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Data;
using UserApi.Core.Models;
using UserApi.Core.Errors;
using UserApi.Services.Cache;
namespace UserApi.Controllers
{
    [ApiController]
    [Route("api")]
    [Authorize(Roles = "Admin,Operator")]
    public class UnitController : ControllerBase
    {
        private readonly ApiDbContext _db;
        private readonly CacheInvalidationService _invalidation;

        public UnitController(ApiDbContext db, CacheInvalidationService invalidation)
        {
            _db = db;
            _invalidation = invalidation;
        }
        [HttpGet("units")]
        [ProducesResponseType(typeof(IReadOnlyList<UnitListItemDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Units(CancellationToken ct)
            => Ok(await _db.Units.AsNoTracking()
                .OrderBy(x => x.Name)
                .Select(x => new UnitListItemDto(x.UnitId, x.Name, x.Name_fa, x.Symbol, x.Description))
                .ToListAsync(ct));

        [HttpGet("units/{id:int}")]
        [ProducesResponseType(typeof(UnitDetailDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Unit(int id, CancellationToken ct)
        {
            var result = await _db.Units.AsNoTracking()
                .Where(x => x.UnitId == id)
                .Select(x => new UnitDetailDto(x.UnitId, x.Name, x.Name_fa, x.Symbol, x.Description))
                .SingleOrDefaultAsync(ct);
            return result is null ? NotFound() : Ok(result);
        }

        public record CreateUnitDto(string Name, string? Symbol, string? Name_fa, string? Description);
        public record UpdateUnitDto(string Name, string? Symbol, string? Name_fa, string? Description);
        public record UnitListItemDto(int UnitId, string Name, string Name_fa, string? Symbol, string? Description);
        public record UnitDetailDto(int UnitId, string Name, string Name_fa, string? Symbol, string? Description);

        [HttpPost("units")]
        [ProducesResponseType(typeof(UnitDetailDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> CreateUnit([FromBody] CreateUnitDto dto, CancellationToken ct)
        {
            var name = (dto.Name ?? "").Trim();
            var name_fa = (dto.Name_fa ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(name_fa))
                return Error(UnitErrors.NameRequired);
            if (await _db.Units.AnyAsync(x => x.Name == name, ct))
                return Error(UnitErrors.AlreadyExists);
            if (await _db.Units.AnyAsync(x => x.Name_fa == name_fa, ct))
                return Error(UnitErrors.AlreadyExists);
            var entity = new Unit
            {
                Name = name,
                Name_fa = name_fa,
                Symbol = dto.Symbol?.Trim(),
                Description = dto.Description
            };
            _db.Units.Add(entity);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateAdminCatalogAsync(ct);
            await _invalidation.InvalidateProductListsAsync(ct);
            return Ok(ToResponse(entity));
        }

        [HttpPut("units/{id:int}")]
        [ProducesResponseType(typeof(UnitDetailDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> UpdateUnit(int id, [FromBody] UpdateUnitDto dto, CancellationToken ct)
        {
            var entity = await _db.Units.FirstOrDefaultAsync(x => x.UnitId == id, ct);
            if (entity == null) return NotFound();

            var name = (dto.Name ?? "").Trim();
            var name_fa = (dto.Name_fa ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(name_fa))
                return Error(UnitErrors.NameRequired);

            if (await _db.Units.AnyAsync(x => x.UnitId != id && x.Name == name, ct))
                return Error(UnitErrors.AlreadyExists);
            if (await _db.Units.AnyAsync(x => x.UnitId != id && x.Name_fa == name_fa, ct))
                return Error(UnitErrors.AlreadyExists);

            entity.Name = name;
            entity.Name_fa = name_fa;
            entity.Symbol = dto.Symbol?.Trim();
            entity.Description = dto.Description?.Trim();
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateAdminCatalogAsync(ct);
            await _invalidation.InvalidateProductListsAsync(ct);
            return Ok(ToResponse(entity));
        }

        [HttpDelete("units/{id:int}")]
        public async Task<IActionResult> DeleteUnit(int id, CancellationToken ct)
        {
            if (await _db.Products.AnyAsync(p => p.UnitId == id, ct))
                return Error(UnitErrors.InUse);

            var entity = await _db.Units.FirstOrDefaultAsync(x => x.UnitId == id, ct);
            if (entity == null)
                return NotFoundError(UnitErrors.NotFound);

            _db.Units.Remove(entity);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateAdminCatalogAsync(ct);
            await _invalidation.InvalidateProductListsAsync(ct);
            return Ok();
        }
        private static UnitDetailDto ToResponse(Unit entity) =>
            new(entity.UnitId, entity.Name, entity.Name_fa, entity.Symbol, entity.Description);

        private IActionResult Error(ErrorDefinition error)
        {
            return BadRequest(new
            {
                error.Code,
                error.Message
            });
        }

        private IActionResult NotFoundError(ErrorDefinition error)
        {
            return NotFound(new
            {
                error.Code,
                error.Message
            });
        }
    }

    
}
