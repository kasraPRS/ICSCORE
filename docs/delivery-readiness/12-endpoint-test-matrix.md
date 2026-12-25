# 12 Endpoint Test Matrix

This matrix is intentionally conservative: only areas with current direct tests are marked covered.

| Area | Controller | Endpoint/Method | Authorization | Validation | Unit Test | Integration Test | Security Test | Concurrency Test | Status |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Pricing | `PricingController` / service | Quote calculation and validation | JWT on public quote endpoints | Partial | Yes | Yes | No | No | Conditionally Ready |
| Service Area | `ServiceAreasController`, `AdminServiceAreasController` | Lookup/admin geometry/H3 | Mixed Admin/Operator/JWT | Yes | Yes | Yes | Partial | Partial | Conditionally Ready |
| Inventory Reservation | `InventoryReservationsController` | Create/capture/release/query | JWT/Admin | Yes | Yes | Yes | No | Yes | Conditionally Ready |
| Order State | `AdminOrdersController`, `CustomerOrdersController` | transitions/refunds/cancel/payment | Mixed | Yes | Yes | Yes | Partial | Yes | Conditionally Ready |
| Outbox | `AdminOutboxController`, jobs | dispatch/replay/cancel/cleanup | Admin/Operator | Partial | Yes | Yes | No | Partial | Conditionally Ready |
| Catalog/Category/Lookups | `CategoryController`, `BrandController`, `UnitController`, `SupplierController` | create/update/delete/tree/lookups | Admin/Operator | Partial | No | Yes | No | No | Partially Covered |
| Delivery Schedule | `DeliveryScheduleController` / service | dates/slots/validate | Public endpoints | Partial | No | Yes | No | No | Partially Covered |
| Auth/User/OTP | `AuthManagementController`, `OtpService`, repository/handlers | register/login/OTP generate/verify | Public auth endpoints | Partial | Yes, including `SecurityArchitectureTests.GenerateOtp_InProduction_DoesNotExposeOtpEvenWhenFeatureFlagIsEnabled`, `OtpServiceTests.GenerateOtpAsync_StoresSaltedHashInsteadOfPlaintextOtp`, and attempt-limit tests | OTP repository PostgreSQL integration | Production OTP exposure, plaintext-storage, and brute-force lockout regression | `OtpServiceTests.VerifyOtpAsync_WhenTwoRequestsRace_ConsumesOtpOnce` | Partially Covered |
| Card | `CardController` / service | prefix check | Public endpoint | Yes | Yes | No | No | No | Partially Covered |
| Notification | `NotificationController` / service | send/process | Missing explicit auth | Partial | No | Yes | No | No | Not Ready |
| Cache | `AdminCacheHealthController`, cache services | health/cache ops | Admin on health | Partial | Yes | No live Redis | Partial | No | Not Ready |
| Basket | `AdminBasketsController`, `UserBasketsController` | CRUD/list/pricing preview | Mixed | Partial | No | Yes, publish/visibility, active-product, duplicate-item, and quantity validation | No | No | Partially Covered |
| Fulfillment | `AdminFulfillmentController`, `MockFulfillmentController`, jobs/client | sync/register/status/mock endpoints | Admin/Operator for admin sync; mock disabled in Production | Partial | Yes, HTTP client contract + `SecurityArchitectureTests.MockFulfillment_InProduction_ReturnsNotFound` | Partial indirect + client contract | Admin authorization and mock production exposure regression | No | Partially Covered |
| Financial | `CardController`, `CardDetailController`, wallet, commented transaction | cards/wallet/order payment/transaction | Mixed/commented | Partial | Yes | CardDetail PostgreSQL + order-payment wallet debit | No | Yes, payment debit idempotency | Partially Covered |
| Job Scheduler | `JobController` | schedule-job | Admin | Partial | `SecurityArchitectureTests.SensitiveControllers_RequireExpectedRoles` | No | Authorization reflection test | No | Not Ready |
