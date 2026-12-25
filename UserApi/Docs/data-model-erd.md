# ICSCORE Modular ERD

آخرین به‌روزرسانی: 2026-07-30

## Finance و Order

```mermaid
erDiagram
    AspNetUsers ||--|| Wallets : owns
    AspNetUsers ||--o{ AuthSessions : opens
    AspNetUsers ||--o{ CustomerOrders : places
    CustomerOrders ||--|{ CustomerOrderItems : snapshots
    CustomerOrders ||--o{ OrderStatusHistories : audits
    CustomerOrders ||--o{ OrderRefunds : requests
    CustomerOrders ||--|| PaymentIntents : has
    PaymentIntents ||--o{ PaymentAttempts : retries
    PaymentIntents ||--o| PaymentTransactions : settles
    PaymentAttempts ||--o| PaymentTransactions : verifies
    Wallets ||--o{ PaymentTransactions : funds
    Wallets ||--o{ WalletLedgerEntries : records
    PaymentTransactions ||--o{ WalletLedgerEntries : references
    PaymentTransactions ||--o{ OrderRefunds : refunds
    OrderRefunds ||--o{ WalletLedgerEntries : credits
    PaymentTransactions ||--o{ OutboxMessages : emits
```

## Pricing، Inventory و Fulfillment

```mermaid
erDiagram
    PriceLists ||--o{ ProductPrices : contains
    Products ||--o{ ProductPrices : prices
    PricingRuleSets ||--o{ PricingRules : defines
    PricingQuotes }o--|| PricingRuleSets : versions
    ShoppingBaskets ||--o{ shoppingBasketItems : contains
    Products ||--o{ shoppingBasketItems : selected
    CustomerOrders ||--o{ InventoryReservations : reserves
    InventoryReservations ||--o{ InventoryReservationItems : contains
    InventoryReservations ||--o{ InventoryReservationAuditLogs : audits
    Products ||--o{ InventoryReservationItems : reserves
    Products ||--o{ InventoryLots : stocked
    Products ||--o{ ProductBarcodes : identifies
    CustomerOrders ||--o{ OutboxMessages : publishes
    OutboxMessages ||--o{ InboxMessages : deduplicates
    OutboxMessages ||--o{ OutboxAdminAuditLogs : audits
```

## Delivery و Service Area

```mermaid
erDiagram
    ServiceAreas ||--o{ ServiceAreaH3Cells : accelerates
    ServiceAreas ||--o{ ServiceAreaAuditLogs : audits
    ServiceAreas ||--o{ ServiceAreaExceptionDates : overrides
    DeliveryTimeWindows ||--o{ DeliveryDaySlots : schedules
    DeliveryDaySlots ||--o{ DeliveryReservations : allocates
    CustomerOrders ||--o{ DeliveryReservations : books
    DeliveryPlanningPolicies ||--o{ DeliveryDaySlots : governs
```

این ERD وابستگی‌های اصلی را نشان می‌دهد؛ ستون‌ها و constraintهای دقیق در
`ApiDbContextModelSnapshot` و migrationهای versioned مرجع نهایی schema هستند.
روابط مالی، history و audit با delete behavior محدودشده نگه‌داری می‌شوند و
triggerهای append-only تغییر یا حذف مستقیم سوابق حیاتی را رد می‌کنند.
