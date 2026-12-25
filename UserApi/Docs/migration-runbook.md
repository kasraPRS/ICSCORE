# Migration Runbook

آخرین به‌روزرسانی: 2026-07-30

## قبل از اجرا

1. از دیتابیس backup قابل restore بگیرید.
2. migrationهای pending را در artifact همان release فهرست کنید.
3. preflightهای migration را روی clone داده Production اجرا کنید.
4. مطمئن شوید role اجراکننده اجازه DDL، trigger و extension موردنیاز را دارد.
5. workerهای write-heavy را در پنجره rollout کنترل کنید.

## اجرای تک‌نمونه

هیچ API instance در startup، migration یا seed اجرا نمی‌کند. migration فقط به
عنوان release job با یکی از دو فرمان زیر اجرا می‌شود:

```bash
dotnet UserApi.dll --migrate
dotnet UserApi.dll --migrate-and-seed
```

فرمان تا پایان کار PostgreSQL advisory lock با شناسه ثابت
`7264684683690001` را روی یک connection مستقل نگه می‌دارد؛ بنابراین دو release
job هم‌زمان migration را اجرا نمی‌کنند. failure با exit code غیرصفر پایان
می‌یابد، lock با بسته‌شدن connection آزاد می‌شود و deployment برنامه نباید قبل
از موفقیت این job ادامه پیدا کند.

## مسیرهای پشتیبانی‌شده

- زنجیره تاریخی Git از اولین migration تا
  `20260730145711_HardenCatalogBusinessKeys`.

دو migration سازگاری زیر مشکل تاریخی ساخت دوباره‌ی `UserAddresses` را بدون
ویرایش migrationهای قبلی رفع می‌کنند:

- `20260623092000_BridgeDuplicateUserAddresses`
- `20260623094000_ReconcileDuplicateUserAddresses`

در زنجیره تاریخی، جدول اول موقتاً rename، migration تکراری اجرا، داده و identity
به جدول canonical منتقل و جدول موقت حذف می‌شود. روی دیتابیس deployشده‌ای که
migration تکراری را دارد و روی baseline جدید، هر دو migration no-op هستند.

## Finance rollout

Migrationهای finance قبل از `NOT NULL` و FK، داده قدیمی را preflight و backfill
می‌کنند. Currency نرمال می‌شود؛ trigger append-only فقط در transaction migration
برای normalization کنترل‌شده موقتاً disable و بلافاصله enable می‌شود. هر خطا
کل migration transaction را rollback می‌کند.

## Validation پس از اجرا

```bash
dotnet ef migrations has-pending-model-changes \
  --project UserApi/UserApi.csproj \
  --startup-project UserApi/UserApi.csproj \
  --context ApiDbContext
```

سپس وجود جدول‌ها/constraintها، تعداد history، triggerهای ledger/snapshot،
backfillهای Payment Intent/Attempt و readiness endpoint را بررسی کنید.

## Rollback و forward-fix

- migrationهای finance/auth `Down` ساختاری دارند، اما rollback داده مالی یا
  session history باید فقط پس از ارزیابی retention و restore انجام شود.
- bridge تاریخی `UserAddresses` عمداً forward-only است؛ `Down` با خطای واضح
  متوقف می‌شود تا داده به‌صورت ضمنی حذف نشود.
- برای شکست پس از rollout، روش ترجیحی forward-fix migration است.
- برای rollback عبورکننده از bridge، backup را restore و artifact قبلی را
  deploy کنید؛ اجرای `Down` خودکار مجاز نیست.

## Migrationهای readiness

- `HardenDeliveryCapacity`: preflight ظرفیت، FK و counter؛ triggerهای deferred.
- `EnforceRefundAndFinancialGraph`: preflight مالی، سقف refund و graph/ledger.
- `HardenInventoryInvariants`: CHECKهای `NOT VALID` سپس `VALIDATE`.
- `HardenAuditUtcAndDomainForeignKeys`: بدون backfill زمان؛ FK orphan preflight؛
  تاریخچه‌های حساس append-only.
- `EnforceValidNonOverlappingPrices`: نیازمند مجوز `btree_gist`؛ exclusion
  constraint ممکن است lock کوتاه DDL بگیرد.
- `AddOperationalQueryIndexes`: indexها خارج transaction و با
  `CONCURRENTLY IF NOT EXISTS` ساخته می‌شوند.
- `EnforceOutboxStateInvariants`: state/attempt/event schema را preflight و
  validate می‌کند.
- `HardenCatalogBusinessKeys`: قبل از indexهای concurrent گزارش duplicate را
  متوقف می‌کند.

برای duplicateهای catalog ابتدا
`Database/Reconciliation/catalog-duplicate-preflight.sql` را اجرا کنید. هیچ
migration این اختلاف‌ها را خودکار merge یا حذف نمی‌کند.

## Recovery و forward-fix

- شکست preflight: deployment را متوقف، query گزارش‌شده را اجرا و cleanup
  تأییدشده کسب‌وکار را در migration مستقل انجام دهید.
- index concurrent نامعتبر: فقط index دارای `pg_index.indisvalid = false` را با
  `DROP INDEX CONCURRENTLY` حذف و job را retry کنید.
- failure پس از DDL مالی/audit: rollback کورکورانه ممنوع؛ backup و reconciliation
  را بررسی و forward-fix بسازید.
- timestampهای قدیمی عمداً backfill نشده‌اند. اصلاح آن‌ها فقط با تطبیق منبع
  authoritative و ثبت audit مجاز است.
