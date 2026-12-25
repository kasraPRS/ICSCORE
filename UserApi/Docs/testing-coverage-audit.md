# ICSCORE Backend Testing Coverage Audit

Last updated: 2026-07-30

## Baseline

- Solution: `UserApi.sln`
- Test project: `UserApi.Tests`
- Integration database source: local PostgreSQL or `ICSCORE_TEST_POSTGRES`
- Current verified command: `dotnet test UserApi.Tests/UserApi.Tests.csproj -c Release --no-build --no-restore`
- Current result: `179 passed, 0 failed, 0 skipped`

## Verified Covered Areas

| Area | Evidence |
| --- | --- |
| Service Area / Polygon / H3 | `ServiceAreaTests` |
| Inventory Reservation | `InventoryReservationServiceTests` |
| Order State Machine | `OrderStateMachineTests` |
| Transactional Outbox / Inbox | `OutboxTests` |
| Pricing Engine | `PricingEngineTests` |
| Card prefix service behavior | `CardAndCacheTests` |
| Redis cache abstraction behavior without real Redis | `CardAndCacheTests` |
| Notification persistence | `NotificationServiceTests` |
| Delivery Schedule validation and availability | `DeliveryScheduleTests` |
| OTP generation/verification lifecycle | `OtpServiceTests` |
| Delivery capacity and concurrent expiry release | `DeliveryScheduleTests` (100 capacity races) |
| Wallet double-spend and refund ceiling | `PricingEngineTests`, `WalletPaymentTests` (100 races each) |
| Financial graph and read-only reconciliation | `WalletPaymentTests`, `financial-reconciliation.sql` |
| Inventory overselling and DB checks | `InventoryReservationServiceTests` (100 races) |
| Pricing overlap and invalid ranges | `PricingConstraintTests` |
| Required FK, append-only audit and timezone defaults | `DataIntegrityHardeningTests` |
| Outbox poison، expired lease و سازگاری consumer قبلی با payload فعلی | `OutboxTests` |
| Catalog API contracts and normalized business keys | `CatalogApiContractTests`, `CatalogBusinessKeyTests` |

## Fixes Verified During This Pass

- Pricing tests now seed price validity windows and rule-set effective dates relative to the same clock used by the engine under test.
- `CardRepository.GetCardsByUserEmailAsync` no longer throws `NotImplementedException`.
- `CardService.CheckCardPrefixAsync` validates short or blank card numbers at the service boundary.
- `IOtpRepository.GetOtpAsync` now has a nullable return contract matching repository behavior.

## Remaining Gaps

These areas exist in controllers/services but still need broader direct coverage before they can be called delivery-ready:

| Area | Current Gap |
| --- | --- |
| Catalog public browsing | Needs endpoint/service tests for category, basket, and product listing/detail filters. |
| Admin Product CRUD | Needs tests for create/update/activation/barcode/price/inventory-lot workflows. |
| Category / Brand / Unit / Supplier / Store | Core contract and normalized-key coverage exists; destructive delete/authorization matrices still need expansion. |
| Basket admin and user browsing | Needs package creation/update/item validation, publish/active behavior, pricing preview behavior. |
| Fulfillment Integration | Partially exercised through pricing/order flow, but needs dedicated client failure/idempotency/state sync tests. |
| Authentication / User Management | OTP lifecycle now covered, but registration/login/role/wallet creation need direct tests. |
| CardDetail | Needs add/update/delete/list ownership tests and sensitive-field handling review. |
| Wallet / Transaction | Payment/refund/concurrency is covered; commented legacy `TransactionController` still needs product decision. |
| Admin Cache Health | Cache abstraction is tested; live Redis health endpoint still needs env-gated integration testing. |
| Job Scheduler | Needs Hangfire scheduling tests and removal of console-only/error-swallowing behavior. |
| Notification delivery | Persistence is covered; external delivery remains simulated/development-only. |

## Audit Notes

- Static scan found 35 controller files, 37 service files, and 12 repository files.
- Static scan found many HTTP attributes; `TransactionController` is commented out and should be treated as inactive code until a compatibility decision is made.
- Remaining TODO: `UserApi/Controllers/CategoryController.cs` documents a recursive `ParentCategoryId` response issue.
- The external Persian software project assessment and commercial proposal was located. Detailed reconciliation with the code is still pending.
