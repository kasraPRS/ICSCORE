# گزارش مهندسی مدل داده و قرارداد API

تاریخ اجرا: 2026-07-30
Branch: `fix/production-readiness-85-plus`

این گزارش شواهد release محلی را ثبت می‌کند. اعداد performance مربوط به
PostgreSQL محلی و query-only هستند و معیار ظرفیت Production نیستند.

## نتیجه اجرایی

- چرخه مالی با `PaymentIntent`، `PaymentAttempt` و `PaymentTransaction` صریح
  شده و debit، ثبت Order، ledger و Outbox در یک transaction انجام می‌شود.
- Ledger با trigger دیتابیس append-only است و debit همزمان با row lock و
  conditional update از double-spend جلوگیری می‌کند.
- Full/Partial Refund، سقف مجموع Refund، retry، idempotency، credit ledger،
  همگام‌سازی وضعیت و Outbox اتمیک پیاده‌سازی شده‌اند.
- snapshot مالی Order پس از settlement با trigger دیتابیس تغییرناپذیر است.
- PAN و CVV ذخیره نمی‌شوند؛ مدل کارت فقط fingerprint، BIN و last-four نگه
  می‌دارد.
- refresh token فقط به‌شکل SHA-256 hash ذخیره می‌شود؛ rotation، token family،
  reuse detection، revoke و فهرست sessionهای scopeشده به مالک اضافه شده‌اند.
- health live/ready، metrics عملیاتی و tracing دامنه‌های Auth، Order، Refund و
  Outbox اضافه شده‌اند.
- دو migration سازگاری افزایشی، تعارض تاریخی `UserAddresses` را بدون حذف یا
  بازنویسی migrationهای قبلی رفع می‌کنند.
- ظرفیت Delivery، سقف Refund، graph مالی، موجودی، تاریخچه‌های حساس، قیمت‌های
  هم‌پوشان، business keyهای Catalog و state ماشین Outbox اکنون invariant
  دیتابیسی و تست رقابتی PostgreSQL دارند.
- list سفارش کاربر و Admin با keyset pagination محدود به ۲۰۰ رکورد و indexهای
  هم‌راستا اجرا می‌شوند؛ Fulfillment و Outbox نیز partial index عملیاتی دارند.
- migration از startup همه API instanceها حذف شده و فقط command تک‌نمونه
  دارای PostgreSQL advisory lock آن را اجرا می‌کند.

## Build و Test

| Gate | نتیجه |
| --- | --- |
| Release build | 0 error، 66 warning |
| Full suite Release | 179 passed، 0 failed، 0 skipped |
| Outbox target suite | 8 passed، 0 failed، 0 skipped |
| Restore locked | passed |
| Publish | passed |
| Vulnerability audit | هیچ package آسیب‌پذیر |
| Pending model changes | 0 |

۶۶ warning قدیمی Nullable/naming همچنان debt پروژه‌اند؛ بنابراین این release
ادعای zero-warning ندارد.

## Migration

### Fresh database

آخرین schema روی PostgreSQL واقعی و زنجیره تاریخی committed اعمال شد:

- ۳۷ ردیف در `__EFMigrationsHistory`
- هر دو bridge و migration تکراری تاریخی در history
- جدول canonical `UserAddresses` موجود و جدول موقت legacy حذف‌شده
- آخرین migration برابر `20260730145711_HardenCatalogBusinessKeys`

### Historical upgrade

fixture از checkpoint تاریخی `20260623091620_init address` شروع، تعارض شناخته‌شده
history را طبق bridge ثبت و سپس تا migration سی‌وهفتم upgrade کرد. اجرای
همین مسیر روی clone واقعی Production هنوز Not Verified است.

راهبرد اجرا و forward-fix در
[`migration-runbook.md`](migration-runbook.md) مستند است.

## OpenAPI و Health

سند واقعی برنامه اجرا و parse شد:

- OpenAPI `3.0.1`
- ۱۵۱ path
- ۱۰۶ schema
- تمام routeهای زیر حاضر بودند:
  - `/api/AuthManagement/sessions/refresh`
  - `/api/AuthManagement/sessions/logout`
  - `/api/AuthManagement/sessions`
  - `/api/v1/payments/{paymentTransactionId}`
  - `/api/v1/wallet`
  - `/health/live`
  - `/health/ready`
- `/health/live` و `/health/ready` هر دو `Healthy`

قرارداد خطا از RFC 7807 با `application/problem+json`، `code` و `traceId`
استفاده می‌کند. خطاهای ownership برای جلوگیری از enumeration، «وجود ندارد» و
«متعلق به کاربر دیگر است» را یکسان پاسخ می‌دهند.

## Query Plan

Dataset اختصاصی شامل ۱۰۰ کاربر، ۱۰۰٬۰۰۰ ledger entry و ۱۰۰٬۰۰۰ session بود.

| Query | Plan | Shared hits | Execution |
| --- | --- | ---: | ---: |
| آخرین ۵۰ ledger entry کاربر | backward index scan روی `IX_WalletLedgerEntries_UserId_WalletLedgerEntryId` | 53 | 0.229 ms |
| lookup refresh-token hash | index scan روی `IX_AuthSessions_RefreshTokenHash` | 4 | 0.045 ms |

هر دو plan از index هدف استفاده کردند و sequential scan نداشتند.

## Performance

`pgbench 17.10` با ۱۶ client، ۴ thread، prepared mode و ۸ ثانیه:

| Query | Samples | p50 | p95 | p99 | Failed | Average | TPS |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Wallet ledger | 708,561 | 0.109 ms | 0.334 ms | 1.116 ms | 0 | 0.180 ms | 88,677.070 |
| Auth refresh lookup | 1,185,736 | 0.072 ms | 0.174 ms | 0.679 ms | 0 | 0.108 ms | 148,423.606 |

اسکریپت‌های seed و اجرای قابل‌تکرار در `tools/benchmarks` قرار دارند. runner فقط
نام دیتابیس `ICSCOREFinanceBenchmark` را می‌پذیرد تا اجرای تصادفی روی دیتابیس
دیگر رخ ندهد.

## امنیت داده

- CVV از Entity، schema، request و response حذف شده است.
- PAN فقط در request ثبت/ویرایش کارت به‌صورت گذرا دریافت می‌شود؛ persist،
  log یا echo نمی‌شود و فقط fingerprint، BIN، last-four و شماره ماسک‌شده باقی
  می‌مانند.
- provider reference فقط شناسه غیرحساس است.
- refresh token plaintext persist نمی‌شود.
- logهای دامنه شناسه و نتیجه عملیاتی دارند، نه token، PAN یا payload حساس.
- artifactهای محلی benchmark/test و secretهای موقت در Git ثبت نشده‌اند.
- اسکن high-confidence روی تمام فایل‌های tracked در `HEAD` هیچ private key،
  access key، GitHub/Slack/OpenAI/Google token یا JWT literal پیدا نکرد.
- دو credential literal یافت‌شده فقط fixtureهای صریح test هستند
  (`test-only-auth-session-secret...` و `Password!123`) و در artifact برنامه یا
  تنظیمات runtime حضور ندارند.

## محدودیت‌های خارجی و ریسک باقی‌مانده

- repository مربوط به PWA یا Admin در این Workspace وجود ندارد؛ در نتیجه
  سازگاری compile-time آن‌ها قابل اثبات نبود. OpenAPI route/schema evidence
  برای هماهنگی client فراهم شده است.
- قراردادهای جدید Finance، Auth، Card، Contact و Notification DTOهای مجزا
  دارند، اما ممیزی ایستا در کل سطح legacy، ۱۸۳ action با `IActionResult` و فقط
  ۱۱ action با `ActionResult<T>` صریح نشان داد. بنابراین تبدیل compile-time
  typed برای تمام endpointهای legacy ادعا نمی‌شود. انجام امن آن به repository
  و contract testهای PWA/Admin نیاز دارد و باید ماژول‌به‌ماژول، با حفظ
  compatibility انجام شود.
- callback امضاشدهٔ provider بیرونی بدون contract امضا، credential sandbox و
  مستندات provider قابل پیاده‌سازی دفاع‌پذیر نیست. جریان wallet داخلی Verify
  را جدا کرده و callback عمومیِ بدون امضا اضافه نشده است.
- Upgrade از clone واقعی Production اجرا نشد؛ در عوض زنجیره تاریخی committed و
  یک دیتابیس legacy دارای داده مالی روی PostgreSQL واقعی آزمایش شد. پیش از
  Production باید همین runbook روی clone تحت کنترل DBA اجرا شود.
- تست multi-node، failover، latency شبکه و dataset هم‌اندازه Production خارج
  از شواهد این اجراست.

## اسناد همراه

- [`data-model-catalog.md`](data-model-catalog.md)
- [`data-model-erd.md`](data-model-erd.md)
- [`migration-runbook.md`](migration-runbook.md)
