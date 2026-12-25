# ارزیابی مجدد آمادگی Production

تاریخ: 2026-07-30

### مشخصات نسخه

- Branch: `fix/production-readiness-85-plus`
- Commit نهایی: `HEAD` در زمان handoff
- Base Commit: `3214836b43860fc928d1f3e0e1fc1d864a42a3f6`
- Working Tree: باید در handoff پاک باشد
- PostgreSQL version: `17.10 (Homebrew)`
- Migrationهای جدید:
  - `20260730141654_HardenDeliveryCapacity`
  - `20260730142552_EnforceRefundAndFinancialGraph`
  - `20260730143757_HardenInventoryInvariants`
  - `20260730144125_HardenAuditUtcAndDomainForeignKeys`
  - `20260730144534_EnforceValidNonOverlappingPrices`
  - `20260730145015_AddOperationalQueryIndexes`
  - `20260730145424_EnforceOutboxStateInvariants`
  - `20260730145711_HardenCatalogBusinessKeys`

### نتیجه Findingها

| Finding | وضعیت قبل | وضعیت بعد | شواهد | Commit |
|---|---|---|---|---|
| DM-CRITICAL-001 Delivery overbooking | Not Fixed | Closed | row lock، constraint و trigger سازگاری counter؛ ۱۰۰ race با connection مستقل | `b14efca` |
| DM-CRITICAL-002 Over-refund | Not Fixed | Closed | trigger سقف aggregate، lock Payment، ۱۰۰ insert هم‌زمان و SQL مستقیم | `65eeca5` |
| DM-CRITICAL-003 Financial graph | Not Fixed | Closed | ADR، FK/triggerهای coherence، ledger-controlled wallet و reconciliation صفر | `65eeca5` |
| DM-HIGH-001 Inventory | Not Fixed | Closed | سه CHECK موجودی، preflight و ۱۰۰ race oversell | `1f0dd81` |
| DM-HIGH-002 Delivery lifecycle/exception date | Not Fixed | Closed | release idempotent، closure و ساعات استثنایی بر اساس timezone ناحیه | `b14efca`, `53b130e` |
| DM-HIGH-003 Audit/history | Not Fixed | Closed | trigger append-only برای history/auditهای حساس و حذف cascadeهای خطرناک | `d627830` |
| DM-HIGH-004 UTC/timezone | Not Fixed | Closed | اصلاح ۲۲ default به `CURRENT_TIMESTAMP`؛ تست UTC و Asia/Tehran؛ بدون backfill کور | `d627830` |
| DM-HIGH-005 Domain foreign keys | Not Fixed | Closed | orphan preflight، FKهای User/Order/Session/Notification/Inventory و delete behavior محدود | `d627830` |
| DM-HIGH-006 CI/CD/migration gate | Not Fixed | Closed | Jenkins روی solution/test واقعی؛ فرمان migration تک‌نمونه با advisory lock؛ تمام gateها محلی موفق | `e8b5f30` |
| DM-HIGH-007 Order/Fulfillment performance | Not Fixed | Closed | keyset pagination، چهار index هم‌راستا و EXPLAIN واقعی بدون seq scan | `9be02d4` |
| DM-HIGH-008 Pricing constraints | Not Fixed | Closed | CHECKهای مبلغ/بازه/currency و GiST exclusion؛ رقابت overlap فقط یک برنده | `d627830` |
| DM-MEDIUM-001 Entity leak/API contract | Not Fixed | Partially Closed | DTO جدا برای Create/Update/List/Detail، contract test و OpenAPI diff؛ build کلاینت‌های بیرونی در دسترس نبود | `ebf5349` |
| DM-MEDIUM-002 Catalog business keys | Not Fixed | Closed | duplicate preflight و unique expression index برای Name/SKU/Barcode | `08e0e22` |
| DM-MEDIUM-003 Outbox/Inbox governance | Not Fixed | Closed | schema/state CHECK، lease/poison/retry/dead-letter و contract نسخه قبلی consumer با payload فعلی | `4987c23`, `c229ec0` |
| DM-LOW-001 Repository/docs | Not Fixed | Closed | runbook، ERD، catalog، گزارش‌ها و حذف tracking هفتادوشش artifact بدون حذف فایل محلی | `0accf63`, commit اسناد |

### نتایج فنی

- Restore: موفق؛ `dotnet restore UserApi.sln --locked-mode`
- Release Build: موفق؛ ۰ error و ۶۶ warning قدیمی nullable/naming
- Full Tests: `179 passed, 0 failed, 0 skipped`
- PostgreSQL Integration Tests: موفق روی دیتابیس disposable با PostgreSQL/PostGIS و connectionهای مستقل
- Publish: موفق؛ ۸۱ فایل و `UserApi.dll`
- Pending Model Changes: صفر
- Fresh Migration: موفق؛ fixture دیتابیس مجاز را drop/create و زنجیره کامل را اعمال کرد
- Historical Upgrade: موفق از checkpoint تاریخی `20260623091620_init address` تا آخرین migration
- Schema Drift: مدل EF با snapshot آخر یکسان؛ pending model changes صفر
- Vulnerability Audit: هیچ package آسیب‌پذیر مستقیم یا transitive گزارش نشد

### نتایج هم‌زمانی

| سناریو | تعداد دور | نتیجه | شواهد |
|---|---:|---|---|
| Delivery ظرفیت یک | ۱۰۰ | در هر دور دقیقاً یک برنده؛ counter برابر active reservations | `DeliveryScheduleTests` |
| Capacity expiry release | ۱ race دو فراخوانی | ظرفیت دقیقاً یک‌بار آزاد شد | `DeliveryScheduleTests` |
| Wallet double-spend دو Order | ۱۰۰ | در هر دور دقیقاً یک پرداخت؛ Balance و debit درست | `PricingEngineTests` |
| Refund aggregate | ۱۰۰ writer | مجموع effective refund از Payment عبور نکرد | `WalletPaymentTests` |
| Refund idempotent completion | ۱ race دو فراخوانی | یک credit ledger و یک اثر مالی | `WalletPaymentTests` |
| Inventory oversell | ۱۰۰ | دقیقاً یک reservation فعال و stock نامنفی | `InventoryReservationServiceTests` |
| Refresh-token rotation | ۱ race دو فراخوانی | فقط یک rotation موفق | `AuthSessionServiceTests` |
| Payment callback duplication | callback تکراری | یک capture و یک اثر مالی | `OrderStateMachineTests` |
| Pricing overlap | ۱ race دو writer | دقیقاً یک price range ذخیره شد | `PricingConstraintTests` |
| Outbox poison/expired lease | ۲ سناریو | poison مانع پیام سالم نشد؛ lease منقضی بازیابی شد | `OutboxTests` |

### نتایج SQL منفی

| قاعده | SQL مستقیم رد شد؟ | Constraint/Trigger |
|---|---|---|
| Wallet Balance بدون Ledger | بله | `TR_Wallets_LedgerControlled` |
| Ledger با User/Wallet نامرتبط | بله | `TR_WalletLedgerEntries_ApplyBalance` و FKها |
| Attempt با Amount/Currency متفاوت | بله | `TR_PaymentAttempts_GraphCoherence` |
| Transaction مربوط به Order دیگر | بله | `TR_PaymentTransactions_GraphCoherence` |
| Refund بیش از Payment | بله | `TR_OrderRefunds_AggregateCeiling` |
| Update/Delete Ledger | بله | `TR_WalletLedgerEntries_AppendOnly` |
| تغییر snapshot مالی Order تسویه‌شده | بله | trigger محافظ snapshot مالی |
| Update/Delete history/audit | بله | `reject_append_only_audit_mutation()` |
| موجودی منفی یا Reserved بیش از OnHand | بله | `CK_InventoryLots_*` |
| قیمت منفی/بازه معکوس/بازه هم‌پوشان | بله | `CK_ProductPrices_*`, `EX_ProductPrices_NoOverlap` |
| FKهای User/Order/Session نامعتبر | بله | FKهای migration `HardenAuditUtcAndDomainForeignKeys` |

### Reconciliation مالی

- Wallet/Ledger mismatch: ۰
- Payment/Refund mismatch: ۰
- Payment/Order mismatch: ۰
- Currency mismatch: ۰
- Orphan financial records: ۰

اسکریپت read-only
`Database/Reconciliation/financial-reconciliation.sql` پس از Full Suite صفر
ردیف برگرداند و هیچ داده‌ای را اصلاح نکرد.

### Query Plan

Dataset محلی: ۲۰٬۰۰۰ Order و ۱۰٬۰۰۰ Outbox، در transaction و با rollback.

| مسیر | Index استفاده‌شده | Actual rows | Rows removed | Execution time | Buffer usage | ریسک Scale |
|---|---|---:|---:|---:|---|---|
| Order کاربر | `IX_CustomerOrders_User_CreatedAt_Id` | ۵۰ | ۰ | 0.026 ms | shared hit=4 | skew و cache سرد روی clone بررسی شود |
| Order ادمین | `IX_CustomerOrders_CreatedAt_Id` | ۵۰ | ۰ | 0.036 ms | shared hit=4 | bloat و write amplification پایش شود |
| Fulfillment sync | `IX_CustomerOrders_FulfillmentSync` | ۵۰ | ۰ | 0.054 ms | shared hit=5 | نسبت رکوردهای open در Production سنجیده شود |
| Outbox pending | `IX_OutboxMessages_PendingDispatch` | ۵۰ | ۰ | 0.033 ms | shared hit=10 | backlog بزرگ و retry storm load-test شود |

### Migration Readiness

- Fresh install: موفق روی دیتابیس disposable از صفر تا ۳۷ migration
- Historical upgrade: موفق از checkpoint تاریخی و reconciliation تعارض شناخته‌شده `UserAddresses`
- Production-like clone: Not Verified؛ clone پاک‌سازی‌شده در اختیار نبود
- Lock duration: indexهای بزرگ `CONCURRENTLY` و constraintها `NOT VALID`/`VALIDATE`؛ زمان واقعی Production Not Verified
- Backfill: preflight-first؛ timestamp قدیمی عمداً بدون منبع authoritative backfill نشد
- Forward-fix: روش اصلی و مستند
- Recovery: backup/restore، تشخیص invalid concurrent index و توقف deployment در شکست preflight مستند است

### امتیاز مجدد

امتیاز تفکیکی قبلی در ورودی ممیزی موجود نبود؛ فقط مجموع `59/100` اعلام شده
بود، بنابراین اعداد تفکیکی قبل ساخته نشده‌اند.

| حوزه | قبل | بعد | شواهد |
|---|---:|---:|---|
| صحت مدل دامنه و مالکیت داده | — | ۱۰/۱۲ | aggregate، snapshot و source-of-truth ADR |
| روابط، کلیدها و Constraintها | — | ۱۱/۱۲ | FK/CHECK/trigger/business key |
| مدل مالی و حسابرسی | — | ۱۴/۱۵ | refund ceiling، graph و reconciliation |
| Transaction و Concurrency | — | ۱۱/۱۲ | raceهای ۱۰۰ دور با connection مستقل |
| Migration و Upgrade | — | ۱۰/۱۲ | fresh/historical/drift؛ clone واقعی موجود نبود |
| امنیت و حریم خصوصی | — | ۸/۱۰ | audit package، ownership و داده حساس؛ تست نفوذ خارج scope |
| Index و Performance | — | ۸/۱۰ | plan واقعی محلی؛ load Production-like باقی است |
| API Contract | — | ۶/۷ | DTO/contract/OpenAPI؛ کلاینت بیرونی موجود نبود |
| Audit، Outbox و Idempotency | — | ۶/۶ | append-only، lease، poison و state guards |
| مستندات و نگهداشت | — | ۴/۴ | ADR، ERD، catalog، runbook و cleanup |
| مجموع | ۵۹/۱۰۰ | ۸۸/۱۰۰ | فقط شواهد اجراشده امتیاز گرفته‌اند |

### حکم فنی پیشنهادی

```text
امتیاز مستند: 88/100
Critical باز: 0
High باز: 0
آمادگی Staging: بله
آمادگی Production: مشروط به gateهای محیطی زیر
موارد Not Verified: clone پاک‌سازی‌شده Production، اجرای واقعی Jenkins، build کلاینت‌های PWA/Admin، UAT/restore drill و load چندگرهی
شرایط لازم برای ارزیابی مجدد: اجرای runbook روی clone، Jenkins سبز، backup/restore drill، UAT مسیرهای بحرانی و تأیید query plan/load در محیط پذیرش
```

نسخه دقیق دو مرجع نام‌برده (`Pasted markdown(8).md` و نسخه
`...FA_RTL_Fixed.docx`) در workspace نبود. نسخه نزدیک سند تجاری
`ICSCORE_Software_Project_Assessment_Execution_Commercial_Proposal_FA.docx`
به‌صورت read-only بررسی شد و شروط پذیرش آن—صفر Critical/High، موفقیت مسیرهای
Order/Payment/Refund/Delivery/Fulfillment و Migration مطابق Runbook—با این
گزارش هم‌راستا است.
