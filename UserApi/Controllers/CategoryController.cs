using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Data;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs;
using UserApi.Helper;
using UserApi.Services.Cache;

namespace UserApi.Controllers
{
    [ApiController]
    [Route("api")]
    [Authorize(Roles = "Admin,Operator")]
    public class CategoryController : ControllerBase
    {
        private readonly ApiDbContext _db;
        private readonly ICacheService _cache;
        private readonly CacheInvalidationService _invalidation;
        public CategoryController(ApiDbContext db, ICacheService cache, CacheInvalidationService invalidation)
        {
            _db = db;
            _cache = cache;
            _invalidation = invalidation;
        }
        [HttpGet("categories")]
        public async Task<IActionResult> Categories(CancellationToken ct)
        {
            var version = await _invalidation.GetVersionAsync(CacheKeys.CategoryTreeVersion, ct);
            var key = CacheKeys.CategoryTree(version);
            var cached = await _cache.GetAsync<List<CategoryTreeDto>>(key, ct);
            if (cached is not null) return Ok(cached);

            var categoriesFlat = await _db.Categories
            .AsNoTracking()
            .Select(c => new CategoryTreeDto
            {
                CategoryId = c.CategoryId,
                ParentCategoryId = c.ParentCategoryId,
                Name = c.Name,
                Name_fa = c.Name_fa,
                IconName = c.IconName,
                Description = c.Description
            })
            .ToListAsync(ct);

            var categoriesTree = BuildTree(categoriesFlat);
            await _cache.SetAsync(key, categoriesTree, CacheTtls.CategoryTree, ct);
            return Ok(categoriesTree);
        }

private static List<CategoryTreeDto> BuildTree(
    List<CategoryTreeDto> categories)
{
    var lookup = categories.ToDictionary(x => x.CategoryId);

    var roots = new List<CategoryTreeDto>();

    foreach (var category in categories)
    {
        if (category.ParentCategoryId == null)
        {
            roots.Add(category);
        }
        else if (lookup.TryGetValue(category.ParentCategoryId.Value, out var parent))
        {
            parent.Children.Add(category);
        }
    }

    return roots;
}


        [HttpPost("category")]
        public async Task<IActionResult> CreateCategory([FromBody] CreateCategoryDTO dto, CancellationToken ct)
        {

            var name = (dto.Name ?? "").Trim();
            var name_fa = (dto.Name_fa ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(name_fa)) return BadRequest("Name is required");
            if (dto.ParentCategoryId is not null && !await _db.Categories.AnyAsync(x => x.CategoryId == dto.ParentCategoryId, ct))
                return BadRequest("ParentCategoryId not found");

            var entity = new Category
            {
                Name = name,
                Name_fa = name_fa,
                IconName = dto.IconName,
                Description = dto.Description,
                ParentCategoryId = dto.ParentCategoryId
            };

            _db.Categories.Add(entity);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateCategoryAsync(ct);
            return Ok(MapCategory(entity));
        }

        [HttpPut("category/{id:int}")]
        public async Task<IActionResult> UpdateCategory(int id, [FromBody] CreateCategoryDTO dto, CancellationToken ct)
        {
            var entity = await _db.Categories.FirstOrDefaultAsync(x => x.CategoryId == id, ct);
            if (entity == null) return NotFound();

            var name = (dto.Name ?? "").Trim();
            var name_fa = (dto.Name_fa ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name)) return BadRequest("Name is required");
            if (dto.ParentCategoryId == id) return BadRequest("Category cannot be its own parent");
            if (dto.ParentCategoryId is not null && !await _db.Categories.AnyAsync(x => x.CategoryId == dto.ParentCategoryId, ct))
                return BadRequest("ParentCategoryId not found");
            if (dto.ParentCategoryId is not null && await WouldCreateCycleAsync(id, dto.ParentCategoryId.Value, ct))
                return BadRequest("Category hierarchy cannot contain cycles");

            entity.Name = name;
            entity.Name_fa = name_fa;
            entity.IconName = dto.IconName;
            entity.Description = dto.Description;
            entity.ParentCategoryId = dto.ParentCategoryId;
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateCategoryAsync(ct);
            return Ok(MapCategory(entity));
        }

        [HttpDelete("category/{id:int}")]
        public async Task<IActionResult> DeleteCategory(int id, CancellationToken ct)
        {
            if (await _db.Products.AnyAsync(p => p.CategoryId == id, ct))
                return BadRequest("Category is in use by products");

            if (await _db.Categories.AnyAsync(c => c.ParentCategoryId == id, ct))
                return BadRequest("Category has children");

            var entity = await _db.Categories.FirstOrDefaultAsync(x => x.CategoryId == id, ct);
            if (entity == null) return NotFound();

            _db.Categories.Remove(entity);
            await _db.SaveChangesAsync(ct);
            await _invalidation.InvalidateCategoryAsync(ct);
            return Ok();
        }

        private async Task<bool> WouldCreateCycleAsync(int categoryId, int candidateParentId, CancellationToken ct)
        {
            var visited = new HashSet<int> { categoryId };
            int? currentId = candidateParentId;

            while (currentId is not null)
            {
                if (!visited.Add(currentId.Value))
                    return true;

                currentId = await _db.Categories
                    .AsNoTracking()
                    .Where(x => x.CategoryId == currentId.Value)
                    .Select(x => x.ParentCategoryId)
                    .FirstOrDefaultAsync(ct);
            }

            return false;
        }

        private static CategoryResponseDto MapCategory(Category category) => new()
        {
            CategoryId = category.CategoryId,
            ParentCategoryId = category.ParentCategoryId,
            Name = category.Name,
            Name_fa = category.Name_fa,
            IconName = category.IconName,
            Description = category.Description
        };
    }

    public sealed class CategoryResponseDto
    {
        public int CategoryId { get; set; }
        public int? ParentCategoryId { get; set; }
        public string Name { get; set; } = "";
        public string Name_fa { get; set; } = "";
        public string? IconName { get; set; }
        public string? Description { get; set; }
    }
}
