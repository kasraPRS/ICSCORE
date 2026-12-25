# Redis Hardening Report — Rotinio

**Date:** 2026-07-03  
**Scope:** Local/LAN development laboratory  
**Previous score:** 58/100  
**Updated production-readiness score:** **78/100**  
**Build:** 0 errors  

## خلاصه اجرایی

Redis و رفتار Cache بک‌اند به‌صورت عملی سخت‌سازی و دوباره آزمایش شدند. مشکل اصلی قبلی، یعنی انتظار بیش از ۲۰ ثانیه هنگام قطع Redis، برطرف شد. اولین درخواست پس از قطع Redis اکنون حداکثر حدود ۶۰۷ میلی‌ثانیه منتظر می‌ماند و سپس از PostgreSQL پاسخ می‌گیرد؛ درخواست‌های بعدی به کمک circuit breaker در حدود ۲۴ تا ۵۹ میلی‌ثانیه پاسخ می‌گیرند.

Redis اکنون فقط روی loopback در دسترس است، احراز هویت اجباری دارد، حافظه آن به ۱۲۸MB محدود شده و سیاست `allkeys-lru` دارد. persistence عمداً برای Cache غیرفعال شده است تا Redis پس از restart با داده‌های قدیمی برنگردد. تمام رمزهای Redis، PostgreSQL، JWT، seed admin و Fulfillment از source خارج و در .NET User Secrets محلی ذخیره شدند.

Cache در حالت سالم، قطع Redis و بازیابی مجدد کار می‌کند. Health endpoint در حالت سالم HTTP 200 و هنگام قطع Redis، HTTP 503 با اطلاعات degraded و بدون افشای secret برمی‌گرداند.

این محیط برای توسعه و آزمایش محلی به شکل محسوسی امن‌تر و پایدارتر شده است، اما هنوز cloud-grade Production نیست؛ TLS، High Availability، failover چندنودی، monitoring مرکزی و secret manager سازمانی در این محیط Homebrew پیاده نشده‌اند.

## Technical summary

The backend now enforces an application-level Redis operation deadline and a short circuit breaker. The first Redis failure opens the circuit for two seconds, allowing subsequent cache operations to bypass Redis immediately and use PostgreSQL as the source of truth.

Redis is password-protected, loopback-only, memory-bounded, configured with `allkeys-lru`, and runs without AOF/RDB persistence because it is used exclusively as a disposable cache. Credentials are loaded through .NET User Secrets in Development and no Redis credential is committed.

Operational tests confirmed authenticated cache use, invalidation, fail-open behavior, degraded health reporting, automatic recovery, and stable warm-cache performance.

## Redis configuration: before and after

| Setting | Before | After |
|---|---|---|
| Version | 8.8.0 | 8.8.0 |
| Bind | `127.0.0.1 ::1` | `127.0.0.1 ::1` |
| LAN exposure | Not listening on LAN | Verified connection refused on `192.168.31.163:6379` |
| Protected mode | yes | yes |
| Port | 6379 | 6379 |
| Authentication | none | Strong password required |
| Unauthenticated `PING` | `PONG` | `NOAUTH Authentication required` |
| Authenticated `PING` | N/A | `PONG` |
| Max memory | unlimited (`0`) | 128MB |
| Eviction policy | `noeviction` | `allkeys-lru` |
| Idle timeout | 0 | 0 |
| TCP keepalive | 300s | 60s |
| AOF | disabled | disabled |
| RDB save schedule | enabled | disabled |
| Persistence files | Existing RDB could reload | Old `dump.rdb` removed |

Raw snapshots:

- [redis-before.txt](./redis-before.txt)
- [redis-after.txt](./redis-after.txt)
- [persistence-security-restart.txt](./persistence-security-restart.txt)

### Persistence decision

PostgreSQL remains the source of truth and every cached value can be reconstructed. Redis persistence was therefore disabled. This avoids loading stale cache data and unnecessary disk writes. A clean restart was verified with zero keys, followed by successful automatic cache reconstruction.

## Backend changes

### Strongly typed configuration

`CacheOptions` now includes:

- `Enabled`
- `Provider`
- `ConnectionString`
- `InstanceName`
- `DefaultTtlMinutes`
- `ConnectTimeoutMs`
- `SyncTimeoutMs`
- `AsyncTimeoutMs`
- `ConnectRetry`
- `AbortOnConnectFail`
- `KeepAliveSeconds`
- `FailureFallbackEnabled`
- `MaxFailureDelayMs`
- `FailureCircuitBreakSeconds`

Development defaults:

```text
Connect/Sync/Async timeout: 500ms
Application failure deadline: 500ms
Circuit break duration: 2s
Connect retry: 0
Abort on connect fail: false
Keepalive: 30s
```

Production configuration is safe-by-default: Redis is disabled until a secret connection string and explicit enable flag are supplied externally.

### Fail-fast cache fallback

`RedisCacheService` now:

- bounds GET/SET/REMOVE with `WaitAsync`;
- returns `null` on GET failure so controllers read PostgreSQL;
- logs SET/REMOVE failures without failing business operations;
- does not swallow caller-request cancellation;
- opens a shared two-second circuit after a Redis failure;
- bypasses subsequent cache operations immediately while the circuit is open;
- automatically closes the circuit after a successful Redis operation.

### StackExchange.Redis configuration

The registration now configures:

- `ConnectTimeout`
- `SyncTimeout`
- `AsyncTimeout`
- `ConnectRetry`
- `AbortOnConnectFail`
- `KeepAlive`
- `ExponentialRetry` reconnect policy

### Health endpoint

The Admin health endpoint reports:

- `healthy`
- `redisReachable`
- `enabled`
- `cacheProvider`
- `environment`
- `configuredTtlMinutes`
- `responseTimeMs`
- `redisPingMs`
- safe exception type in `lastError`

It does not return endpoint credentials or passwords.

## Secret management

A `UserSecretsId` was added to the project. Local Development secrets are stored outside Git at:

```text
~/.microsoft/usersecrets/Rotinio-UserApi-Local/secrets.json
```

The following were migrated out of `appsettings.json`:

- Redis connection password
- PostgreSQL application connection string
- Hangfire connection string
- JWT signing secret
- Admin and Operator seed passwords
- Fulfillment password

Production must use a real secret manager or injected environment variables, not .NET User Secrets.

## Build and startup

```text
Build succeeded.
0 Error(s)
```

The API was also started while Redis was fully stopped. Startup completed and the API listened on port 5224, proving Redis is not a startup dependency.

## Security validation

| Test | Result |
|---|---|
| Redis without password | PASS — `NOAUTH` |
| Redis with local secret | PASS — `PONG` |
| Protected mode | PASS |
| IPv4 loopback bind | PASS |
| IPv6 loopback bind | PASS |
| LAN IP connection | PASS — refused |
| Password committed to Git | PASS — no Redis secret committed |
| Local credential survives restart | PASS |

Because Redis is loopback-only, host firewall exposure is currently minimized. If LAN binding is ever enabled, restrict port 6379 at the firewall to specific application hosts, use ACL users, and require TLS or a secure tunnel.

## Healthy health-check result

```json
{
  "healthy": true,
  "redisReachable": true,
  "enabled": true,
  "cacheProvider": "Redis",
  "environment": "Development",
  "configuredTtlMinutes": 10,
  "responseTimeMs": 32.939,
  "redisPingMs": 0.1388,
  "lastError": null
}
```

## Failure and recovery test

### Before hardening

| Endpoint | Redis down |
|---|---:|
| Categories | timeout after 20.002s |
| Baskets | timeout after 20.003s |
| Products | timeout after 20.006s |

### After timeout-only change, before circuit breaker

Versioned endpoints still performed several sequential Redis operations and took about three seconds. This intermediate implementation was rejected and improved.

### Final behavior with circuit breaker

| Request while Redis stopped | HTTP | Latency |
|---|---:|---:|
| Categories — first failure | 200 | 607ms |
| Baskets | 200 | 59ms |
| Products | 200 | 29ms |
| Basket detail | 200 | 34ms |
| Product detail | 200 | 24ms |
| Health | 503 | 20ms |

The API process remained alive and responses came from PostgreSQL.

Degraded health response:

```json
{
  "healthy": false,
  "redisReachable": false,
  "enabled": true,
  "cacheProvider": "Redis",
  "environment": "Development",
  "configuredTtlMinutes": 10,
  "responseTimeMs": 1.5979,
  "lastError": "RedisConnectionException"
}
```

Concurrent fallback benchmark with Redis stopped:

| Requests | Concurrency | Failures | Mean | P95 | P99 | Max |
|---:|---:|---:|---:|---:|---:|---:|
| 200 | 20 | 0 | 54.7ms | 6ms | 8ms | 523ms |

After Redis restarted:

- no API restart was required;
- health returned HTTP 200;
- cache keys were recreated;
- cold and warm endpoint requests returned HTTP 200.

Evidence:

- [failure-test-circuit.txt](./failure-test-circuit.txt)
- [benchmark-redis-down-summary.txt](./benchmark-redis-down-summary.txt)
- [recovery-test.txt](./recovery-test.txt)

## Cache invalidation

| Entity | Result | Evidence |
|---|---|---|
| Product | PASS | Detail key removed; next GET returned updated name |
| Category | PASS | Version changed; next GET returned updated name |
| Basket | PASS | Detail key removed; next GET returned updated active state |
| Offer | Not testable | No cached Offer read/mutation endpoint exists |

Every temporary test mutation was reverted. PostgreSQL remained the source of truth.

Evidence: [invalidation-test.txt](./invalidation-test.txt).

## Performance retest

Local ApacheBench, 1,000 requests per endpoint, concurrency 20:

| Endpoint | Cold latency | Warm mean | P95 | P99 | Requests/sec | Errors |
|---|---:|---:|---:|---:|---:|---:|
| Categories | 53.6ms | 1.70ms | 2ms | 12ms | 11,798 | 0 |
| Basket list | 39.5ms | 1.55ms | 2ms | 3ms | 12,884 | 0 |
| Basket detail | 36.0ms | 1.31ms | 2ms | 2ms | 15,293 | 0 |
| Product list | 19.4ms | 3.47ms | 4ms | 20ms | 5,757 | 0 |
| Product detail | 23.4ms | 2.80ms | 4ms | 7ms | 7,152 | 0 |
| Admin categories | 16.6ms | 1.65ms | 2ms | 6ms | 12,138 | 0 |
| Admin lookups | 20.5ms | 1.33ms | 2ms | 2ms | 14,996 | 0 |

Redis after benchmark:

```text
used_memory: 1.40MB
used_memory_peak: 1.42MB
maxmemory: 128MB
policy: allkeys-lru
errors: 0
```

Evidence:

- [benchmark-healthy.txt](./benchmark-healthy.txt)
- [benchmark-warm-summary.tsv](./benchmark-warm-summary.tsv)
- [memory-after-benchmark.txt](./memory-after-benchmark.txt)

## Commands used

Sensitive values were loaded into shell variables and are omitted here.

```bash
redis-cli CONFIG GET bind protected-mode port maxmemory maxmemory-policy timeout tcp-keepalive appendonly save
redis-cli CONFIG SET maxmemory 134217728
redis-cli CONFIG SET maxmemory-policy allkeys-lru
redis-cli CONFIG SET tcp-keepalive 60
redis-cli CONFIG SET appendonly no
redis-cli CONFIG SET save ""
redis-cli CONFIG SET requirepass "<generated-local-secret>"
redis-cli CONFIG REWRITE
brew services restart redis
dotnet user-secrets set --project UserApi/UserApi.csproj Redis:ConnectionString "<redacted>"
dotnet build UserApi.sln --no-restore
dotnet run --project UserApi/UserApi.csproj --no-build --launch-profile http
ab -l -k -n 1000 -c 20 http://127.0.0.1:5224/api/catalog/categories
brew services stop redis
ab -l -k -n 200 -c 20 http://127.0.0.1:5224/api/catalog/categories
brew services start redis
```

## Before/after readiness

| Area | Before | After |
|---|---:|---:|
| Redis-down request behavior | 20s+ timeout | 200 response; first ≤607ms, subsequent 24–59ms |
| Health degraded mode | Limited | Explicit 503 diagnostics |
| Redis authentication | None | Required |
| Memory limit | Unlimited | 128MB |
| Eviction | noeviction | allkeys-lru |
| LAN exposure | Loopback | Loopback verified |
| Secrets in source | Present | Migrated to User Secrets |
| Clean disposable-cache restart | Not guaranteed | Verified zero-key restart |
| Readiness score | 58/100 | **78/100** |

## Remaining risks and limitations

1. **No High Availability.** Homebrew Redis is a single process on one host.
2. **No TLS.** Loopback-only access reduces local risk but does not replace TLS in Production.
3. **No managed secret store.** User Secrets are suitable only for Development.
4. **No network blackhole/packet-loss test.** Connection refusal was tested; Production must also test packet drops and DNS failure.
5. **No multi-node cache-invalidation test.** Version keys are suitable for horizontal application scaling, but multiple app nodes were not deployed locally.
6. **Product cache hits still query inventory.** This is deliberate freshness behavior but reduces database offload.
7. **Offer caching is incomplete.** Keys/invalidation exist, but no cached Offer endpoint is available to validate.
8. **No distributed stampede lock.** The short circuit protects failure mode, not simultaneous cold-key regeneration.
9. **Stale Hangfire recurring-job metadata** references a missing job type and should be removed.
10. **AutoMapper 12.0.1 has a known high-severity advisory** and must be upgraded or formally assessed.

## Exact next steps for real Production

1. Use managed Redis or Redis Sentinel/Cluster with replicas and automatic failover.
2. Enable TLS and ACL-based least-privilege authentication.
3. Store credentials in Vault, AWS Secrets Manager, Azure Key Vault or equivalent.
4. Place Redis on a private subnet/security group; never expose port 6379 publicly.
5. Add metrics and alerts for memory, evictions, hit ratio, latency, reconnects and circuit-open events.
6. Test failover, DNS failure, packet blackhole, latency injection and node replacement.
7. Configure memory based on real dataset cardinality and validate eviction under pressure.
8. Add distributed single-flight/stampede protection for expensive cache keys.
9. Run the E2E suite against multiple API instances and a Production-like remote Redis topology.
10. Resolve the Hangfire and vulnerable dependency issues before release.

## Final verdict

The Redis implementation is now suitable for a hardened local/lab environment and fails open to PostgreSQL within the target sub-second window.

It is **not yet full Production-grade** because HA, TLS, managed secrets and remote failover testing cannot be honestly provided by this single-host Homebrew setup. Updated readiness: **78/100**.
