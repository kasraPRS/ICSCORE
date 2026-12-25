using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Controllers;
using UserApi.Core.Models;
using UserApi.Data;
using UserApi.Services.Cache;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class CategoryControllerTests
{
    private readonly PostgresFixture _fixture;

    public CategoryControllerTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task CreateCategory_WithParent_ReturnsFlatDtoWithoutRecursiveEntityGraph()
    {
        await using var db = _fixture.CreateDbContext();
        var parent = await SeedCategoryAsync(db, parentId: null);
        var controller = CreateController(db);

        var result = await controller.CreateCategory(new CreateCategoryDTO
        {
            Name = Unique("child"),
            Name_fa = Unique("child-fa"),
            ParentCategoryId = parent.CategoryId,
            IconName = "box",
            Description = "child category"
        }, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var body = Assert.IsType<CategoryResponseDto>(ok.Value);
        Assert.True(body.CategoryId > 0);
        Assert.Equal(parent.CategoryId, body.ParentCategoryId);
        Assert.Equal("box", body.IconName);
        Assert.Equal("child category", body.Description);
    }

    [Fact]
    public async Task UpdateCategory_RejectsSelfParent()
    {
        await using var db = _fixture.CreateDbContext();
        var category = await SeedCategoryAsync(db, parentId: null);
        var controller = CreateController(db);

        var result = await controller.UpdateCategory(category.CategoryId, new CreateCategoryDTO
        {
            Name = Unique("self"),
            Name_fa = Unique("self-fa"),
            ParentCategoryId = category.CategoryId
        }, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Category cannot be its own parent", badRequest.Value);
    }

    [Fact]
    public async Task UpdateCategory_RejectsAncestorLoop()
    {
        await using var db = _fixture.CreateDbContext();
        var root = await SeedCategoryAsync(db, parentId: null);
        var child = await SeedCategoryAsync(db, root.CategoryId);
        var grandChild = await SeedCategoryAsync(db, child.CategoryId);
        var controller = CreateController(db);

        var result = await controller.UpdateCategory(root.CategoryId, new CreateCategoryDTO
        {
            Name = root.Name,
            Name_fa = root.Name_fa,
            ParentCategoryId = grandChild.CategoryId
        }, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Category hierarchy cannot contain cycles", badRequest.Value);
    }

    [Fact]
    public async Task DeleteCategory_WithChildren_ReturnsBadRequestAndKeepsParent()
    {
        await using var db = _fixture.CreateDbContext();
        var parent = await SeedCategoryAsync(db, parentId: null);
        await SeedCategoryAsync(db, parent.CategoryId);
        var controller = CreateController(db);

        var result = await controller.DeleteCategory(parent.CategoryId, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Category has children", badRequest.Value);
        Assert.True(await db.Categories.AnyAsync(x => x.CategoryId == parent.CategoryId));
    }

    private static CategoryController CreateController(ApiDbContext db)
    {
        var cache = new NullCacheService();
        return new CategoryController(db, cache, new CacheInvalidationService(cache, db));
    }

    private static async Task<Category> SeedCategoryAsync(ApiDbContext db, int? parentId)
    {
        var category = new Category
        {
            Name = Unique("category"),
            Name_fa = Unique("category-fa"),
            ParentCategoryId = parentId
        };

        db.Categories.Add(category);
        await db.SaveChangesAsync();
        return category;
    }

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";
}
