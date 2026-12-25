# 03 Basket

Status: Not Ready, with publish/visibility, active-product, duplicate-item, and quantity validation hardening completed.

Existing basket admin/user endpoints were inventoried during baseline. Existing pricing tests exercise order quote consistency, not the full basket lifecycle.

## Changes

- Admin create/update/publish now reject a basket that would be published without items.
- Admin item mutation now rejects add/update/remove against a published basket.
- Admin create/add/publish now reject invalid or inactive products.
- Admin create/add/update now reject zero, negative, too-large, and over-precision quantities.
- Basket items now have a database unique index on `(ShoppingBasketId, ProductId)`.
- Admin get no longer calls the pricing engine for an empty draft basket and returns a zero total with no pricing result.
- User-facing basket list/detail/default/quick-expire queries hide empty published baskets and baskets containing inactive products.
- User pricing preview is available only for active, published, non-empty baskets whose products are active.

## Migration Note

`20260717130000_EnforceUniqueBasketItems` adds the unique item index. Before applying it to a non-test database, run a duplicate preflight and resolve any rows returned:

```sql
SELECT "ShoppingBasketId", "ProductId", COUNT(*)
FROM "shoppingBasketItems"
GROUP BY "ShoppingBasketId", "ProductId"
HAVING COUNT(*) > 1;
```

## Tests Added

- `BasketControllerTests.Create_PublishedBasketWithoutItems_ReturnsBadRequestAndDoesNotPersist`
- `BasketControllerTests.Create_WithInactiveProduct_ReturnsBadRequestAndDoesNotPersist`
- `BasketControllerTests.Create_WithTooPreciseQuantity_ReturnsBadRequest`
- `BasketControllerTests.SetPublish_EmptyBasket_ReturnsBadRequestAndKeepsDraft`
- `BasketControllerTests.SetPublish_WithInactiveExistingProduct_ReturnsBadRequestAndKeepsDraft`
- `BasketControllerTests.Update_PublishedBasketWithoutItems_ReturnsBadRequestAndKeepsDraft`
- `BasketControllerTests.RemoveItem_PublishedBasketLastItem_ReturnsBadRequestAndKeepsItem`
- `BasketControllerTests.AddItem_WithInactiveProduct_ReturnsBadRequest`
- `BasketControllerTests.AddItem_ToPublishedBasket_ReturnsBadRequest`
- `BasketControllerTests.AdminGet_EmptyDraftBasket_DoesNotCallPricing`
- `BasketControllerTests.UserList_HidesUnpublishedAndEmptyPublishedBaskets`
- `BasketControllerTests.UserList_HidesBasketWithInactiveProduct`
- `BasketControllerTests.PricingPreview_WithInactiveProduct_ReturnsNotFoundAndDoesNotCreateQuote`
- `BasketControllerTests.DuplicateBasketItem_IsRejectedByPostgresConstraint`

## Commands

- `dotnet build UserApi.sln --no-restore`: passed
- `dotnet test UserApi.Tests/UserApi.Tests.csproj --no-build --filter FullyQualifiedName~BasketControllerTests`: passed, 14 passed, 0 failed, 0 skipped
- `dotnet test UserApi.sln --no-build`: passed three valid sequential runs after this Basket pass, 133 passed, 0 failed, 0 skipped

Previous full regression before this Basket pass:

- `dotnet test UserApi.sln --no-build`: passed three consecutive times, 125 passed, 0 failed, 0 skipped

Note: one attempted parallel full-regression run failed during PostgreSQL fixture preparation because both runs shared the same local test database. The same suite passed again when rerun sequentially.

Required next tests:

- deleted product behavior, because `Product` currently has no soft-delete field or lifecycle model
- inventory unavailable and reservation interaction
- zero/negative quantity via every mutation path, not only create/add precision
- public visibility for expired/category-filtered baskets
- pricing preview consistency against Pricing Engine
- pricing preview alignment with public availability/category/publish-window rules
- duplicate publish/idempotent quote behavior
- changed-after-quote and price-changed-after-quote behavior
- transactional rollback and cache invalidation
- admin/user authorization and ownership matrix

## Delivery Status

Not Ready.
