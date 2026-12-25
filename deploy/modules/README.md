# اجرای محلی امنِ سرویس‌های ICSCO در ICSCORE

این stack برای macOS هم اجرا می‌شود، اما همهٔ اجزای اجرایی داخل Linux Docker اجرا می‌شوند. بنابراین محدودیت عمدی broker (اجرای صرفاً روی Linux) حفظ می‌شود و به proxy مستقیم به ICSCO تبدیل نمی‌گردد.

## قرارداد جریان

1. ادمین ICSCO یک نسخهٔ منتشرشده را به artifact HTTPS، SHA-256 و امضای release متصل می‌کند و subscription را فعال می‌کند.
2. ICSCORE با machine credential فقط `GET /api/v1/modules/desired-state` را pull می‌کند.
3. ICSCORE artifact را فقط از registry allowlisted دریافت، هش و provenance و امضاها را محلی تأیید می‌کند.
4. broker لینوکسی فقط یک installation authorization تأییدشده را به runtime image با digest ثابت اجرا می‌کند.
5. درخواست‌های محصول به runtime محلی هدایت می‌شوند؛ ICSCO در مسیر عملیاتی درخواست قرار ندارد.

## راه‌اندازی

```sh
cp deploy/modules/.env.local.example deploy/modules/.env.local
# مقدارهای CHANGE_ME، policy و کلیدهای public را از secret manager/release process پر کنید.
docker network create --internal icscore-module-gateway
docker compose --env-file deploy/modules/.env.local -f deploy/modules/docker-compose.local.yml up --build
```

`docker network create` فقط یک‌بار لازم است. در production به‌جای `.env.local` از secret manager استفاده شود.

برای ارتقای نصب موجود، API و broker را با هم به‌روزرسانی کنید. مسیرهای artifact و state و socket را مطابق تنظیمات جدید منتقل کنید و runtimeها را روی شبکهٔ `icscore-module-gateway` با نام‌های جدید راه‌اندازی کنید. کلاینت‌های gateway باید headerهای `X-ICSCORE-Module-Installation`، `X-ICSCORE-Module-Credential` و `X-ICSCORE-Module-Instance` را بفرستند.

## گیت‌های پذیرش

- ICSCO: artifact metadata کامل و subscription فعال برای `serviceability`.
- ICSCORE: migrationهای module، دو release signature و یک provenance signature معتبر، policy بازبینی‌شده و registry allowlist.
- runtime: image digest ثابت، Docker network داخلی و broker socket حاضر.
- عملیات: پس از activation، فقط وضعیت `InstalledModules` و health runtime محلی معیار استفاده هستند.
