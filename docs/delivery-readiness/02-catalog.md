# 02 Catalog

## Status

Partially Covered / Not Ready overall.

## Files Reviewed

- `UserApi/Controllers/CategoryController.cs`
- `UserApi/Core/Models/Category.cs`
- `UserApi/Core/Models/DTOs/CategoryTreeDto.cs`
- `UserApi/Controllers/CatalogController.cs`
- `UserApi/Controllers/AdminCatalogController.cs`
- `UserApi/Controllers/AdminProductsController.cs`
- `UserApi/Controllers/BrandsController.cs`
- `UserApi/Controllers/UnitController.cs`
- `UserApi/Controllers/SuppliersController.cs`
- `UserApi/Data/ApiDbContext.cs`

## Changes

- Removed the known `CategoryController` TODO by changing create/update responses from raw `Category` entities to `CategoryResponseDto`.
- Added self-parent protection to update.
- Added ancestor loop detection to update.
- Kept parent-not-found validation.
- Preserved existing routes and response style as much as possible.
- Brand create now requires `Name_fa`.
- Brand update now rejects duplicate English or Persian names independently and updates description.
- Unit create/update now validates duplicate Persian names, and update excludes the current unit from duplicate checks.
- Unit update now persists `Name_fa`, `Symbol`, and `Description`.
- Supplier get-by-id now returns `404` for missing suppliers.
- Supplier create/update now require both English/Persian names and reject duplicate English or Persian names.

## Tests Added

- `CategoryControllerTests.CreateCategory_WithParent_ReturnsFlatDtoWithoutRecursiveEntityGraph`
- `CategoryControllerTests.UpdateCategory_RejectsSelfParent`
- `CategoryControllerTests.UpdateCategory_RejectsAncestorLoop`
- `CategoryControllerTests.DeleteCategory_WithChildren_ReturnsBadRequestAndKeepsParent`
- `CatalogLookupControllerTests.BrandUpdate_RejectsDuplicateEnglishNameEvenWhenPersianNameDiffers`
- `CatalogLookupControllerTests.BrandCreate_RequiresPersianName`
- `CatalogLookupControllerTests.UnitUpdate_AllowsSameUnitNameAndUpdatesPersianNameAndDescription`
- `CatalogLookupControllerTests.UnitUpdate_RejectsDuplicatePersianName`
- `CatalogLookupControllerTests.SupplierGetById_WhenMissing_ReturnsNotFound`
- `CatalogLookupControllerTests.SupplierCreate_RejectsDuplicatePersianName`

## Commands

- `dotnet build UserApi.sln --no-restore`: passed
- `dotnet test UserApi.sln --no-build --filter FullyQualifiedName~CategoryControllerTests`: passed, 4 passed
- `dotnet test UserApi.Tests/UserApi.Tests.csproj --filter FullyQualifiedName~CatalogLookupControllerTests`: passed, 6 passed
- `dotnet test UserApi.sln --no-build`: passed, 115 passed, 0 failed, 0 skipped after Basket lifecycle phase

## Remaining Gaps

Catalog/Product/AdminProduct/Store still need broad direct coverage, and Brand/Unit/Supplier still need broader lifecycle/security coverage:

- CRUD happy paths and validation
- duplicate constraints
- pagination/filter/sort contracts
- authorization and role denial
- product with/without active price
- multiple price lists
- invalid foreign keys
- delete entity in use
- concurrency and rollback
- cache invalidation assertions
- AdminProducts barcode uniqueness across products remains unclear and needs product decision/test coverage.

## Delivery Status

Not Ready.
