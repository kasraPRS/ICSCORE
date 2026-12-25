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
    public class SupplierController : ControllerBase
    {
        private readonly ApiDbContext _db;
        private readonly CacheInvalidationService _invalidation;
        public SupplierController(ApiDbContext db, CacheInvalidationService invalidation)
        {
            _db = db;
            _invalidation = invalidation;
        }

        [HttpGet("suppliers")]
        [ProducesResponseType(typeof(IReadOnlyList<SupplierListItemDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAllSuppliers(CancellationToken ct)
                    => Ok(await _db.Suppliers.AsNoTracking()
                        .OrderBy(x => x.Name)
                        .Select(x => new SupplierListItemDto(
                            x.SupplierId,
                            x.Name,
                            x.Name_fa,
                            x.Phone,
                            x.IsImporter,
                            x.City,
                            x.Address))
                        .ToListAsync(ct));

        [HttpGet("suppliers/{id:int}")]
        [ProducesResponseType(typeof(SupplierDetailDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetSupplierById(int id, CancellationToken ct)
        {
            var entity = await _db.Suppliers.AsNoTracking()
                .Where(supplier => supplier.SupplierId == id)
                .Select(x => new SupplierDetailDto(
                    x.SupplierId,
                    x.Name,
                    x.Name_fa,
                    x.Phone,
                    x.IsImporter,
                    x.City,
                    x.Address))
                .FirstOrDefaultAsync(ct);
            if (entity == null) return NotFound();
            return Ok(entity);
        }

        public record CreateSupplierDto(
            string? Name,
            string? Name_fa,
            string? Phone,
            bool IsImporter,
            string? City,
            string? Address);

        public record UpdateSupplierDto(
            string? Name,
            string? Name_fa,
            string? Phone,
            bool IsImporter,
            string? City,
            string? Address);

        public record SupplierListItemDto(
            int SupplierId,
            string Name,
            string Name_fa,
            string? Phone,
            bool IsImporter,
            string? City,
            string? Address);

        public record SupplierDetailDto(
            int SupplierId,
            string Name,
            string Name_fa,
            string? Phone,
            bool IsImporter,
            string? City,
            string? Address);


        [HttpPost("suppliers")]
        [ProducesResponseType(typeof(SupplierDetailDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> CreateSupplier([FromBody] CreateSupplierDto dto, CancellationToken ct)
        {
            var name = (dto.Name ?? "").Trim();
            var name_fa = (dto.Name_fa ?? "").Trim();
            var phone = (dto.Phone ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(name_fa)) return BadRequest("Name is required");
            if (await _db.Suppliers.AnyAsync(x => x.Name == name, ct)) return BadRequest("Supplier name already exists");
            if (await _db.Suppliers.AnyAsync(x => x.Name_fa == name_fa, ct)) return BadRequest("Supplier name already exists");
            var entity = new Supplier
            {
                Name = name,
                Name_fa = name_fa,
                Phone = phone,
                IsImporter = dto.IsImporter,
                City = dto.City,
                Address = dto.Address
            };
            _db.Suppliers.Add(entity);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateAdminCatalogAsync(ct);
            return Ok(ToResponse(entity));
        }

        [HttpPut("suppliers/{id:int}")]
        [ProducesResponseType(typeof(SupplierDetailDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> UpdateSupplier(int id, [FromBody] UpdateSupplierDto dto, CancellationToken ct)
        {
            var entity = await _db.Suppliers.FirstOrDefaultAsync(x => x.SupplierId == id, ct);
            if (entity == null) return NotFound();

            var name = (dto.Name ?? "").Trim();
            var name_fa = (dto.Name_fa ?? "").Trim();

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(name_fa)) return BadRequest("Name is required");
            if (await _db.Suppliers.AnyAsync(x => x.SupplierId != id && x.Name == name, ct)) return BadRequest("Supplier name already exists");
            if (await _db.Suppliers.AnyAsync(x => x.SupplierId != id && x.Name_fa == name_fa, ct)) return BadRequest("Supplier name already exists");
            entity.Name = name;
            entity.Name_fa = name_fa;
            entity.Phone = dto.Phone?.Trim();
            entity.IsImporter = dto.IsImporter;
            entity.City = dto.City?.Trim();
            entity.Address = dto.Address?.Trim();
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateAdminCatalogAsync(ct);
            return Ok(ToResponse(entity));
        }

        [HttpDelete("suppliers/{id:int}")]
        public async Task<IActionResult> DeleteSupplier(int id, CancellationToken ct)
        {
            if (await _db.InventoryLots.AnyAsync(l => l.SupplierId == id, ct))
                return BadRequest("Supplier is in use by inventory lots");

            var entity = await _db.Suppliers.FirstOrDefaultAsync(x => x.SupplierId == id, ct);
            if (entity == null) return NotFound();

            _db.Suppliers.Remove(entity);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateAdminCatalogAsync(ct);
            return Ok();
        }

        private static SupplierDetailDto ToResponse(Supplier entity) =>
            new(
                entity.SupplierId,
                entity.Name,
                entity.Name_fa,
                entity.Phone,
                entity.IsImporter,
                entity.City,
                entity.Address);
    }
}
