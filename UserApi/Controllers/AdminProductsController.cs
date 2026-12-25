using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Models;
using UserApi.Data;
using UserApi.Services.Cache;

namespace UserApi.Controllers
{
    /// <summary>
    /// Fulfillment / Backoffice product management.
    /// Operator can create/update products + barcodes + prices + inventory lots.
    /// </summary>
    [ApiController]
    [Route("api/admin/products")]
    [Authorize(Roles = "Admin,Operator")]
    public class AdminProductsController : ControllerBase
    {
        private readonly ApiDbContext _db;
        private readonly CacheInvalidationService _invalidation;
        public AdminProductsController(ApiDbContext db, CacheInvalidationService invalidation)
        {
            _db = db;
            _invalidation = invalidation;
        }

        // -------------------- Query --------------------
        [HttpGet]
        public async Task<IActionResult> List([FromQuery] string? q, [FromQuery] int? categoryId, [FromQuery] int? brandId, CancellationToken ct)
        {
            var query = _db.Products.AsNoTracking()
                .Include(x => x.Brand)
                .Include(x => x.Category)
                .OrderByDescending(x => x.ProductId)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(q))
            {
                var s = q.Trim();
                query = query.Where(x => x.SKU.Contains(s) || x.NameFa.Contains(s) || x.NameEn != null && x.NameEn.Contains(s));
            }
            if (categoryId is not null) query = query.Where(x => x.CategoryId == categoryId);
            if (brandId is not null) query = query.Where(x => x.BrandId == brandId);

            var items = await query
                .Select(x => new
                {
                    x.ProductId,
                    x.SKU,
                    x.NameFa,
                    x.NameEn,
                    x.IsActive,
                    Category = x.Category.Name,
                    Brand = x.Brand != null ? x.Brand.Name : null,
                    x.UnitId,
                    x.IsQuickExpire,
                    x.ShelfLifeDays,
                    x.NetWeightUnit,
                    x.NetWeightValue,
                    x.MinStockAlert,
                    x.CreatedAt
                })
                .ToListAsync(ct);

            return Ok(items);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Get(int id, CancellationToken ct)
        {
            var p = await _db.Products.AsNoTracking()
                .Include(x => x.Brand)
                .Include(x => x.Category)
                .Include(x => x.Unit)
                .Include(x => x.Barcodes)
                .Include(x => x.Prices).ThenInclude(pp => pp.PriceList)
                .Include(x => x.InventoryLots).ThenInclude(l => l.Store)
                .Include(x => x.InventoryLots).ThenInclude(l => l.Supplier)
                .FirstOrDefaultAsync(x => x.ProductId == id, ct);
            if (p == null) return NotFound();

            return Ok(new
            {
                p.ProductId,
                p.SKU,
                p.NameFa,
                p.NameEn,
                p.IsActive,
                p.NetWeightValue,
                p.NetWeightUnit,
                p.IsPerishable,
                p.ShelfLifeDays,
                p.IsQuickExpire,
                p.MinStockAlert,
                Category = new { p.CategoryId, p.Category?.Name },
                Brand = p.BrandId != null ? new { p.BrandId, p.Brand?.Name } : null,
                Unit = new { p.UnitId, p.Unit?.Name, p.Unit?.Symbol },
                Barcodes = p.Barcodes.OrderByDescending(b => b.IsPrimary).Select(b => new { b.BarcodeId, b.Barcode, b.BarcodeType, b.IsPrimary }),
                Prices = p.Prices.OrderByDescending(x => x.ValidFrom).Select(x => new { x.ProductPriceId, x.PriceListId, PriceList = x.PriceList.Name, x.PriceIRR, x.ValidFrom, x.ValidTo }),
                Lots = p.InventoryLots.OrderByDescending(x => x.ReceivedAt).Select(l => new { l.LotId, l.StoreId, Store = l.Store.Name, l.SupplierId, Supplier = l.Supplier != null ? l.Supplier.Name : null, l.LotNumber, l.ExpireDate, l.QtyOnHand, l.ReservedQuantity, AvailableToSell = l.QtyOnHand - l.ReservedQuantity, l.CostIRR, l.ReceivedAt })
            });
        }

        // -------------------- Create (IDs) --------------------
        public class CreateProductAdminDto
        {
            public string SKU { get; set; } = null!;
            public string NameFa { get; set; } = null!;
            public string? NameEn { get; set; }
            public int CategoryId { get; set; }
            public int? BrandId { get; set; }
            public int UnitId { get; set; }
            public decimal? NetWeightValue { get; set; }
            public string? NetWeightUnit { get; set; }
            public bool IsPerishable { get; set; }
            public bool IsQuickExpire { get; set; }
            public int? ShelfLifeDays { get; set; }
            public int MinStockAlert { get; set; }
            public List<string> Barcodes { get; set; } = new();
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateProductAdminDto dto, CancellationToken ct)
        {
            dto.SKU = (dto.SKU ?? "").Trim();
            dto.NameFa = (dto.NameFa ?? "").Trim();
            dto.NameEn = dto.NameEn?.Trim();
            if (string.IsNullOrWhiteSpace(dto.SKU)) return BadRequest("SKU is required");
            if (string.IsNullOrWhiteSpace(dto.NameFa)) return BadRequest("NameFa is required");

            if (await _db.Products.AnyAsync(x => x.SKU == dto.SKU, ct)) return BadRequest("SKU already exists");
            if (!await _db.Categories.AnyAsync(x => x.CategoryId == dto.CategoryId, ct)) return BadRequest("Category not found");
            if (!await _db.Units.AnyAsync(x => x.UnitId == dto.UnitId, ct)) return BadRequest("Unit not found");
            if (dto.BrandId is not null && !await _db.Brands.AnyAsync(x => x.BrandId == dto.BrandId, ct)) return BadRequest("Brand not found");

            if (dto.ShelfLifeDays.HasValue && dto.ShelfLifeDays.Value < 0)
                return BadRequest("");
            var p = new Product
            {
                SKU = dto.SKU,
                NameFa = dto.NameFa,
                NameEn = dto.NameEn,
                CategoryId = dto.CategoryId,
                BrandId = dto.BrandId,
                UnitId = dto.UnitId,
                NetWeightValue = dto.NetWeightValue,
                NetWeightUnit = dto.NetWeightUnit,
                IsPerishable = dto.IsPerishable,
                IsQuickExpire = dto.IsQuickExpire,
                ShelfLifeDays = dto.ShelfLifeDays,
                MinStockAlert = dto.MinStockAlert,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            var bcs = dto.Barcodes
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            for (int i = 0; i < bcs.Count; i++)
            {
                p.Barcodes.Add(new ProductBarcode { Barcode = bcs[i], BarcodeType = "EAN", IsPrimary = i == 0 });
            }

            _db.Products.Add(p);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateProductAsync(p.ProductId, ct);
            return Ok(new { p.ProductId });
        }

        // -------------------- Create (resolve by codes/names) --------------------
        public class CreateProductByCodeDto
        {
            public string SKU { get; set; } = null!;
            public string NameFa { get; set; } = null!;
            public string? NameEn { get; set; }

            public string CategoryName { get; set; } = null!;     // e.g. "قهوه و کپسول"
            public string? BrandName { get; set; }                // e.g. "Illy" (optional)
            public string UnitName { get; set; } = null!;         // e.g. "jar"
            public string? description { get; set; }
            public decimal? NetWeightValue { get; set; }
            public string? NetWeightUnit { get; set; }
            public bool IsPerishable { get; set; }
            public bool IsQuickExpire { get; set; }
            public int? ShelfLifeDays { get; set; }
            public int MinStockAlert { get; set; }
            public List<string> Barcodes { get; set; } = new();
        }

        [HttpPost("by-code")]
        public async Task<IActionResult> CreateByCode([FromBody] CreateProductByCodeDto dto, CancellationToken ct)
        {
            dto.SKU = (dto.SKU ?? "").Trim();
            dto.NameFa = (dto.NameFa ?? "").Trim();
            dto.NameEn = dto.NameEn?.Trim();
            dto.CategoryName = (dto.CategoryName ?? "").Trim();
            dto.BrandName = dto.BrandName?.Trim();
            dto.UnitName = (dto.UnitName ?? "").Trim();

            if (string.IsNullOrWhiteSpace(dto.SKU)) return BadRequest("SKU is required");
            if (string.IsNullOrWhiteSpace(dto.NameFa)) return BadRequest("NameFa is required");
            if (string.IsNullOrWhiteSpace(dto.CategoryName)) return BadRequest("CategoryName is required");
            if (string.IsNullOrWhiteSpace(dto.UnitName)) return BadRequest("UnitName is required");
            if (await _db.Products.AnyAsync(x => x.SKU == dto.SKU, ct)) return BadRequest("SKU already exists");

            var category = await _db.Categories.FirstOrDefaultAsync(x => x.Name == dto.CategoryName, ct);
            if (category == null) return BadRequest("CategoryName not found");

            var unit = await _db.Units.FirstOrDefaultAsync(x => x.Name == dto.UnitName, ct);
            if (unit == null) return BadRequest("UnitName not found");

            int? brandId = null;
            if (!string.IsNullOrWhiteSpace(dto.BrandName))
            {
                var brand = await _db.Brands.FirstOrDefaultAsync(x => x.Name == dto.BrandName, ct);
                if (brand == null) return BadRequest("BrandName not found");
                brandId = brand.BrandId;
            }
            if (dto.ShelfLifeDays.HasValue && dto.ShelfLifeDays.Value < 0)
                return BadRequest("");
            var p = new Product
            {
                SKU = dto.SKU,
                NameFa = dto.NameFa,
                NameEn = dto.NameEn,
                CategoryId = category.CategoryId,
                BrandId = brandId,
                UnitId = unit.UnitId,
                NetWeightValue = dto.NetWeightValue,
                NetWeightUnit = dto.NetWeightUnit,
                IsPerishable = dto.IsPerishable,
                IsQuickExpire = dto.IsQuickExpire,
                ShelfLifeDays = dto.ShelfLifeDays,
                MinStockAlert = dto.MinStockAlert,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                Description = dto.description
            };

            var bcs = dto.Barcodes
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            for (int i = 0; i < bcs.Count; i++)
            {
                p.Barcodes.Add(new ProductBarcode { Barcode = bcs[i], BarcodeType = "EAN", IsPrimary = i == 0 });
            }

            _db.Products.Add(p);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateProductAsync(p.ProductId, ct);
            return Ok(new { p.ProductId });
        }

        // -------------------- Update basic fields --------------------
        public class UpdateProductDto
        {
            public string SKU { get; set; } = null!;
            public string NameFa { get; set; } = null!;
            public string? NameEn { get; set; }
            public int CategoryId { get; set; }
            public int? BrandId { get; set; }
            public int UnitId { get; set; }
            public decimal? NetWeightValue { get; set; }
            public string? NetWeightUnit { get; set; }
            public bool IsPerishable { get; set; }
            public bool IsQuickExpire { get; set; }
            public int? ShelfLifeDays { get; set; }
            public int MinStockAlert { get; set; }
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateProductDto dto, CancellationToken ct)
        {
            var p = await _db.Products.FirstOrDefaultAsync(x => x.ProductId == id, ct);
            if (p == null) return NotFound();

            dto.SKU = (dto.SKU ?? "").Trim();
            dto.NameFa = (dto.NameFa ?? "").Trim();
            dto.NameEn = dto.NameEn?.Trim();

            if (string.IsNullOrWhiteSpace(dto.SKU)) return BadRequest("SKU is required");
            if (string.IsNullOrWhiteSpace(dto.NameFa)) return BadRequest("NameFa is required");

            if (await _db.Products.AnyAsync(x => x.ProductId != id && x.SKU == dto.SKU, ct)) return BadRequest("SKU already exists");
            if (!await _db.Categories.AnyAsync(x => x.CategoryId == dto.CategoryId, ct)) return BadRequest("Category not found");
            if (!await _db.Units.AnyAsync(x => x.UnitId == dto.UnitId, ct)) return BadRequest("Unit not found");
            if (dto.BrandId is not null && !await _db.Brands.AnyAsync(x => x.BrandId == dto.BrandId, ct)) return BadRequest("Brand not found");
            if (dto.ShelfLifeDays.HasValue && dto.ShelfLifeDays.Value < 0)
                return BadRequest("");
            p.SKU = dto.SKU;
            p.NameFa = dto.NameFa;
            p.NameEn = dto.NameEn;
            p.CategoryId = dto.CategoryId;
            p.BrandId = dto.BrandId;
            p.UnitId = dto.UnitId;
            p.NetWeightValue = dto.NetWeightValue;
            p.NetWeightUnit = dto.NetWeightUnit;
            p.IsPerishable = dto.IsPerishable;
            p.IsQuickExpire = dto.IsQuickExpire;
            p.ShelfLifeDays = dto.ShelfLifeDays;
            p.MinStockAlert = dto.MinStockAlert;

            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateProductAsync(id, ct);
            return Ok();
        }

        // -------------------- Activate/Deactivate --------------------
        public record SetActiveProductDto(bool IsActive);

        [HttpPatch("{id:int}/active")]
        public async Task<IActionResult> SetActive(int id, [FromBody] SetActiveProductDto dto, CancellationToken ct)
        {
            var p = await _db.Products.FirstOrDefaultAsync(x => x.ProductId == id, ct);
            if (p == null) return NotFound();
            p.IsActive = dto.IsActive;
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateProductAsync(id, ct);
            return Ok();
        }

        // -------------------- Barcodes --------------------
        public record AddBarcodeDto(string Barcode, bool IsPrimary = false, string BarcodeType = "EAN");

        [HttpPost("{id:int}/barcodes")]
        public async Task<IActionResult> AddBarcode(int id, [FromBody] AddBarcodeDto dto, CancellationToken ct)
        {
            var p = await _db.Products.Include(x => x.Barcodes).FirstOrDefaultAsync(x => x.ProductId == id, ct);
            if (p == null) return NotFound();

            var bc = (dto.Barcode ?? "").Trim();
            if (string.IsNullOrWhiteSpace(bc)) return BadRequest("Barcode is required");

            if (p.Barcodes.Any(x => x.Barcode.Equals(bc, StringComparison.OrdinalIgnoreCase)))
                return BadRequest("Barcode already exists for this product");

            if (dto.IsPrimary)
            {
                foreach (var b in p.Barcodes) b.IsPrimary = false;
            }

            p.Barcodes.Add(new ProductBarcode
            {
                Barcode = bc,
                BarcodeType = string.IsNullOrWhiteSpace(dto.BarcodeType) ? "EAN" : dto.BarcodeType.Trim(),
                IsPrimary = dto.IsPrimary
            });

            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateProductAsync(id, ct);
            return Ok();
        }

        [HttpDelete("{id:int}/barcodes/{barcodeId:int}")]
        public async Task<IActionResult> RemoveBarcode(int id, int barcodeId, CancellationToken ct)
        {
            var bc = await _db.ProductBarcodes.FirstOrDefaultAsync(x => x.ProductId == id && x.BarcodeId == barcodeId, ct);
            if (bc == null) return NotFound();
            _db.ProductBarcodes.Remove(bc);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateProductAsync(id, ct);
            return Ok();
        }

        // -------------------- Pricing (sets new active price + logs change) --------------------
        public record SetPriceDto(int PriceListId, long PriceIRR, string? Reason);

        [HttpPost("{id:int}/prices")]
        public async Task<IActionResult> SetPrice(int id, [FromBody] SetPriceDto dto, CancellationToken ct)
        {
            if (dto.PriceIRR <= 0) return BadRequest("PriceIRR must be > 0");
            if (!await _db.PriceLists.AnyAsync(x => x.PriceListId == dto.PriceListId, ct)) return BadRequest("PriceList not found");

            var p = await _db.Products.FirstOrDefaultAsync(x => x.ProductId == id, ct);
            if (p == null) return NotFound();

            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var active = await _db.ProductPrices
                .Where(x => x.ProductId == id && x.PriceListId == dto.PriceListId && x.ValidTo == null)
                .OrderByDescending(x => x.ValidFrom)
                .FirstOrDefaultAsync(ct);

            long? old = active?.PriceIRR;

            if (active != null)
            {
                active.ValidTo = DateTime.UtcNow;
            }

            _db.ProductPrices.Add(new ProductPrice
            {
                ProductId = id,
                PriceListId = dto.PriceListId,
                PriceIRR = dto.PriceIRR,
                ValidFrom = DateTime.UtcNow,
                ValidTo = null
            });

            _db.PriceChangeLogs.Add(new PriceChangeLog
            {
                ProductId = id,
                PriceListId = dto.PriceListId,
                OldPriceIRR = old,
                NewPriceIRR = dto.PriceIRR,
                ChangedAt = DateTime.UtcNow,
                ChangedBy = User?.Identity?.Name ?? "operator",
                Reason = string.IsNullOrWhiteSpace(dto.Reason) ? "Manual price set" : dto.Reason.Trim()
            });

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await _invalidation.InvalidateProductAsync(id, ct);
            return Ok();
        }

        // -------------------- Inventory lots --------------------
        public class AddInventoryLotDto
        {
            public int StoreId { get; set; }
            public int? SupplierId { get; set; }
            public string? LotNumber { get; set; }
            public DateOnly? ExpireDate { get; set; }
            public decimal QtyOnHand { get; set; }
            public long? CostIRR { get; set; }
        }

        [HttpPost("{id:int}/inventory/lots")]
        public async Task<IActionResult> AddLot(int id, [FromBody] AddInventoryLotDto dto, CancellationToken ct)
        {
            if (dto.QtyOnHand < 0) return BadRequest("QtyOnHand must be >= 0");
            if (!await _db.Products.AnyAsync(x => x.ProductId == id, ct)) return NotFound();
            if (!await _db.Stores.AnyAsync(x => x.StoreId == dto.StoreId, ct)) return BadRequest("Store not found");
            if (dto.SupplierId is not null && !await _db.Suppliers.AnyAsync(x => x.SupplierId == dto.SupplierId, ct))
                return BadRequest("Supplier not found");

            var lot = new InventoryLot
            {
                ProductId = id,
                StoreId = dto.StoreId,
                SupplierId = dto.SupplierId,
                LotNumber = string.IsNullOrWhiteSpace(dto.LotNumber) ? null : dto.LotNumber.Trim(),
                ExpireDate = dto.ExpireDate,
                QtyOnHand = dto.QtyOnHand,
                CostIRR = dto.CostIRR,
                ReceivedAt = DateTime.UtcNow
            };
            _db.InventoryLots.Add(lot);
            await _db.SaveChangesAsync(ct);
            return Ok(new { lot.LotId });
        }
    }
}
