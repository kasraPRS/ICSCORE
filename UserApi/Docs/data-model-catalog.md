# ICSCORE Data Model Catalog

آخرین به‌روزرسانی: 2026-07-30

این سند مرجع aggregateها، مالکیت داده، invariantها و indexهای اصلی Backend است.
مقادیر مالی با `numeric(18,2)` و زمان‌های عملیاتی با UTC ذخیره می‌شوند.

## Catalog ماژول‌ها

| ماژول | Aggregate / جدول‌های اصلی | مالکیت و invariantهای مهم |
| --- | --- | --- |
| Identity | `AspNetUsers`, `AspNetRoles`, `AuthSessions`, `Otps` | Refresh token فقط به‌شکل SHA-256 hash ذخیره می‌شود؛ rotation روی row lock و token family انجام می‌شود. |
| Card / Contact | `CardDetails`, `Contacts`, `Banks`, `CardPrefixes` | PAN و CVV ذخیره نمی‌شوند؛ فقط fingerprint، BIN و last-four؛ تمام queryهای کاربر با `UserId` محدود می‌شوند. |
| Catalog | `Products`, `Categories`, `Brands`, `Units`, `Suppliers`, `Stores`, `PriceLists`, `ProductBarcodes` | Nameها پس از trim/case-fold در دامنه جدول یکتا هستند؛ SKU پس از trim/uppercase و Barcode پس از trim به‌صورت سراسری یکتا است؛ Entityهای EF برای Brand/Store/Unit/Supplier/PriceList از request/response جدا هستند. |
| Basket | `ShoppingBaskets`, `shoppingBasketItems`, `BasketCategories` | هر Product در Basket یکتا؛ publish/active مستقل؛ قیمت نهایی از Basket پذیرفته نمی‌شود. |
| Pricing | `PriceLists`, `ProductPrices`, `PricingRuleSets`, `PricingRules`, `PricingQuotes` | Quote دارای version/hash/expiry است؛ محاسبه مبلغ server-side و snapshotشده است. |
| Order | `CustomerOrders`, `CustomerOrderItems`, `OrderStatusHistories`, `OrderRefunds` | transition مرکزی، state version، history ممیزی و snapshot مالی immutable پس از settlement. |
| Payment | `PaymentIntents`, `PaymentAttempts`, `PaymentTransactions` | یک Intent برای هر Order، چند Attempt یکتا، حداکثر یک Transaction موفق، idempotency و provider reference یکتا. |
| Wallet | `Wallets`, `WalletLedgerEntries` | Balance منفی ممنوع؛ Ledger append-only؛ Debit/Credit اتمیک با Payment/Refund/Order/Outbox. |
| Inventory | `InventoryLots`, `InventoryReservations`, `InventoryReservationItems`, audit logs | `0 <= ReservedQuantity <= QtyOnHand` در دیتابیس؛ reserve با قفل/تراکنش، capture و release idempotent؛ oversell با ۱۰۰ دور concurrency واقعی PostgreSQL کنترل می‌شود. |
| Delivery | policy، time window، day slot، capacity override، reservation، audit | `0 <= ReservedCount <= MaxCapacity`، رزرو یکتای Order/Slot، lifecycle اتمیک و exception date با timezone ناحیه در availability اعمال می‌شود. |
| Service Area | `ServiceAreas`, `ServiceAreaH3Cells`, audit | geometry با SRID 4326، validity check، GIST و H3 lookup. |
| Fulfillment | snapshotهای Order، outbox registration، state history | ارسال پس از پرداخت از Outbox؛ state sync فقط از transitionهای معتبر. |
| Messaging | `OutboxMessages`, `InboxMessages`, `OutboxAdminAuditLogs` | EventType/SchemaVersion و state/attempt با CHECK، lease با `SKIP LOCKED`، retry/backoff، inbox dedupe، dead-letter و ادامه batch پس از poison message. |
| Notification | `NotificationRequests` | ثبت درخواست Admin-only، contract محدود و log ساخت‌یافته. |

## Data Dictionary مالی

### `PaymentIntents`

| فیلد | معنا / قاعده |
| --- | --- |
| `PaymentIntentId` | شناسه UUID |
| `OrderId` | یکتا و FK محدودشده به Order |
| `UserId` | مالک پرداخت؛ از JWT/Order گرفته می‌شود |
| `Amount`, `Currency` | snapshot مبلغ مثبت و currency uppercase |
| `Status` | `Pending`, `Processing`, `Succeeded`, `Failed`, `Cancelled` |
| `IdempotencyKey` | یکتا؛ Intent پایدار Order |
| `xmin` | concurrency token PostgreSQL |

### `PaymentAttempts`

| فیلد | معنا / قاعده |
| --- | --- |
| `PaymentIntentId`, `AttemptNumber` | زوج یکتا برای retryهای یک Intent |
| `Provider`, `ProviderAttemptReference` | زوج یکتا؛ فاقد PAN/CVV |
| `IdempotencyKey` | یکتای سراسری درخواست |
| `Status` | `Initiated`, `Processing`, `Verified`, `Failed` |
| `Amount`, `Currency` | باید با Intent و snapshot Order سازگار باشد |

### `PaymentTransactions`

| فیلد | معنا / قاعده |
| --- | --- |
| `PaymentIntentId`, `PaymentAttemptId`, `OrderId` | هر سه یکتا؛ transaction نهایی فقط یک‌بار |
| `Amount`, `RefundedAmount` | `0 <= RefundedAmount <= Amount` |
| `Status` | `Pending`, `Verified`, `Failed`, `PartiallyRefunded`, `Refunded` |
| `ProviderReference` | یکتا و غیرحساس |
| `xmin` | optimistic concurrency token |

### `WalletLedgerEntries`

| فیلد | معنا / قاعده |
| --- | --- |
| `Direction` | `Debit=1`, `Credit=2` |
| `Amount` | مثبت |
| `BalanceAfter` | نامنفی |
| `ReferenceType`, `ReferenceId` | منشأ کسب‌وکاری entry |
| `PaymentTransactionId`, `OrderRefundId` | linkage مالی قابل ممیزی |
| `IdempotencyKey` | یکتا |
| mutation | trigger دیتابیس هر `UPDATE` و `DELETE` را رد می‌کند |

### `OrderRefunds`

Refund به Order و PaymentTransaction متصل است. درخواست و completion هرکدام
idempotency مستقل دارند. مجموع Refundهای باز/موفق از مبلغ Transaction عبور
نمی‌کند و completion همزمان با Credit ledger، Payment/Order status و Outbox در
یک transaction انجام می‌شود.

## Data Dictionary نشست

`AuthSessions` فقط `RefreshTokenHash` با قالب ۶۴ کاراکتر hex نگه می‌دارد.
`FamilyId` lineage rotation، `TokenVersion` ترتیب، `ReplacedBySessionId` جانشین،
و زمان‌های rotate/revoke/expiry وضعیت را قابل ممیزی می‌کنند. استفاده مجدد از
توکن rotate/revoke‌شده تمام family فعال را revoke می‌کند. فهرست و revoke تکی
همیشه با `UserId` مالک scope می‌شوند.

## Indexهای مسیر بحرانی

| Query pattern | Index |
| --- | --- |
| Wallet ledger page by user | `IX_WalletLedgerEntries_UserId_WalletLedgerEntryId` |
| Wallet ledger page by wallet | `IX_WalletLedgerEntries_WalletId_WalletLedgerEntryId` |
| Refresh token lookup | `IX_AuthSessions_RefreshTokenHash` |
| Session list by user | `IX_AuthSessions_UserId_CreatedAtUtc` |
| Payment replay | unique `PaymentAttempts.IdempotencyKey` |
| Payment by order | unique `PaymentTransactions.OrderId` |
| Refund completion replay | unique filtered `OrderRefunds.CompletionIdempotencyKey` |
| Customer order keyset by user | `IX_CustomerOrders_User_CreatedAt_Id` |
| Admin order keyset | `IX_CustomerOrders_CreatedAt_Id` |
| Fulfillment sync | partial expression `IX_CustomerOrders_FulfillmentSync` |
| Outbox pending/lease recovery | partial `IX_OutboxMessages_PendingDispatch`, `IX_OutboxMessages_RetryDispatch`, `IX_OutboxMessages_ExpiredLease` |
| Catalog normalized name | unique expression index برای Brand/Category/Unit/Supplier/Store/PriceList |
| Product SKU / Barcode | `UX_Products_NormalizedSKU`, `UX_ProductBarcodes_GlobalBarcode` |
| Service-area geometry | GIST geometry index و H3 cell index |
