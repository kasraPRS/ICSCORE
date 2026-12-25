# Rotinio Redis Cache — End-to-End Operational Test

**Date:** 2026-07-03  
**Environment:** macOS arm64, localhost, ASP.NET Core/.NET 8, PostgreSQL 18.4, Redis 8.8.0  
**Verdict:** **NOT production-ready**  
**Production readiness score:** **58/100**

## Executive conclusion

Redis caching is functionally active and provides substantial latency and throughput improvements. Normal startup, health, cache creation, cache hits, TTL expiration, invalidation, recovery after restart, database consistency, concurrency up to 500 clients, and a 15-minute stress run all succeeded.

Deployment to Production is **not safe yet**. The decisive blocker is failure behavior: when Redis was deliberately stopped, all three tested cached endpoints failed to return within a 20-second client timeout. The API process remained alive, but the advertised database fallback was not operationally effective. Additional production blockers are unlimited Redis memory with `noeviction`, standalone topology, no authentication/TLS, secrets in application configuration, and no tested HA/failover.

## Test summary

| Area | Result | Evidence |
|---|---:|---|
| Redis process/version/connectivity | PASS | Redis 8.8.0, `PING=PONG` |
| Application startup | PASS with warning | API listened on 5224; stale Hangfire job type error remains |
| Authenticated Redis health | PASS | HTTP 200, healthy, ping 0.2241 ms |
| Cache MISS/HIT | PASS | All discovered cached endpoints created and reused keys |
| Response identity | **FAIL** | Product list cold JSON uses `0.0`; warm JSON uses `0` |
| DB avoidance on HIT | Partial | All except product list/detail; products still query inventory |
| TTL expiration/recreation | PASS | All six unique data-key families recreated with expected TTL |
| Invalidation | PASS/Partial | Products, categories, baskets pass; Offers not implemented/testable |
| Redis restart/recovery | PASS | Same API PID; cold rebuild then warm response |
| Redis unavailable fallback | **FAIL** | Categories, baskets and products all timed out at 20 seconds |
| DB consistency | PASS | All tested cached entities/lookups matched PostgreSQL |
| 10/50/100/500 concurrency | PASS | Zero failed/non-2xx responses |
| 15-minute stress | PASS | 14,655,000 requests, zero failures |
| Memory stability | PASS in tested workload | 1,444,512–1,452,848 Redis bytes; 10 keys stable |

## Phase 1 — Infrastructure

| Metric | Measured value |
|---|---:|
| Redis version | 8.8.0 |
| Mode | standalone |
| Port/bind | 6379; `127.0.0.1 ::1` |
| Connected clients at baseline | 1 |
| Blocked clients | 0 |
| Maximum clients | 10,000 |
| Used memory at baseline | 1.36 MB |
| Peak memory at baseline | 1.39 MB |
| `maxmemory` | **0 (unlimited)** |
| Eviction policy | **noeviction** |
| AOF | **disabled** |
| RDB save policy | `3600 1 300 100 60 10000` |
| Protected mode | enabled |
| Password | **none** |
| TLS | not configured |
| Rejected connections | 0 |
| Evicted keys | 0 |

Full `INFO all` and configuration output: [phase1-infrastructure.txt](./phase1-infrastructure.txt).

## Phase 2 — Application

- API started and listened on `http://0.0.0.0:5224`.
- Redis health endpoint, with an Admin JWT, returned:

```json
{"healthy":true,"enabled":true,"pingMilliseconds":0.2241}
```

- Normal startup produced no Redis connection exception.
- A non-cache background problem was observed: Hangfire repeatedly attempted to load the deleted/missing type `RoutineOrderSchedulerJob`.
- Health evidence: [phase2-health.txt](./phase2-health.txt).

## Phase 3 — Discovered cache surface

| Endpoint | Cache key | TTL | Serialization | Invalidation | Service |
|---|---|---:|---|---|---|
| `GET /api/catalog/categories` | `category:tree:v{version}` | 30 min | `List<CategoryTreeDto>` JSON | `InvalidateCategoryAsync` rotates version | `RedisCacheService` |
| `GET /api/categories` | Same as above | 30 min | `List<CategoryTreeDto>` JSON | Same | `RedisCacheService` |
| `GET /api/catalog/baskets` | `baskets:list:v{version}:{tier}:{quickExpire}:{page}:{size}:{hash}` | 10 min | `JsonElement` JSON | Basket list version rotation | `RedisCacheService` |
| `GET /api/catalog/baskets/{id}` | `basket:{id}` | 10 min | `JsonElement` JSON | Exact deletion plus list rotation | `RedisCacheService` |
| `GET /api/catalog/products` | `products:list:v{version}:{category}:{page}:{size}:{hash}` | 5 min | `JsonElement` JSON | Product list version rotation | `RedisCacheService` |
| `GET /api/catalog/products/{id}` | `product:{id}` | 10 min | `JsonElement` JSON | Exact deletion plus list rotations | `RedisCacheService` |
| `GET /api/admin/catalog/lookups` | `admin:catalog:lookups:v{version}` | 30 min | `JsonElement` JSON | Admin catalog version rotation | `RedisCacheService` |

Version keys have a 365-day TTL. `IDistributedCache` stores each logical key as a Redis hash containing `absexp`, `sldexp`, and `data`. Full discovery evidence: [cache-discovery.txt](./cache-discovery.txt).

`Offer`, `ActiveOffers`, `HomeSummary`, user basket preview and notification keys are declared, but no cached GET implementation for these was found. Offer invalidation could not be exercised end-to-end.

## Phase 4 — Functional MISS/HIT

Each endpoint was flushed, called cold, then called warm five times. Cache Debug logs and EF command logs proved MISS/SET and HIT behavior.

| Endpoint | Cold DB queries | Warm DB queries | Response identity |
|---|---:|---:|---:|
| Categories (public/admin) | 1 | 0 | PASS |
| Basket list | 1 | 0 | PASS |
| Basket detail | 3 | 0 | PASS |
| Product list | 2 | **1** | **FAIL byte identity** |
| Product detail | 4 | **1** | PASS |
| Admin lookups | 6 | 0 | PASS |

Product hits intentionally refresh inventory from PostgreSQL. Therefore they are hybrid cache hits, not database-free hits.

Product-list cold and warm payloads differed only in numeric JSON representation:

```text
cold: "qtyOnHand": 0.0
warm: "qtyOnHand": 0
```

Semantically the numeric values are equal, but strict response identity fails. Raw results: [phase4-functional.tsv](./phase4-functional.tsv).

## Phase 5 and 12 — Direct Redis inspection and memory

After populating all unique endpoints:

| Metric | Result |
|---|---:|
| Total keys | 10 |
| Total `MEMORY USAGE` of keys | 8,592 bytes |
| Average key allocation | 859 bytes |
| Largest key | Admin lookups, 2,108 bytes |
| Second largest | Basket list, 1,628 bytes |
| Smallest keys | Version hashes, 142–158 bytes |

TTL distribution:

- 300 seconds: product list.
- 600 seconds: product detail, basket list, basket detail.
- 1,800 seconds: categories and admin lookups.
- 31,536,000 seconds: version keys.

Redis-wide memory stayed around 1.4 MB because allocator/process overhead dominates this tiny dataset. Values, types, TTLs and per-key sizes are captured in [phase5-12-redis-inspection.txt](./phase5-12-redis-inspection.txt).

## Phase 6 — TTL

Waiting for the configured 5–30 minute TTLs would make the suite unnecessarily long. Each populated data key was operationally shortened to two seconds using `EXPIRE`; after three seconds its absence was verified, then the endpoint was called again. Every key was recreated with its original configured TTL.

| Key family | Original TTL | Expired | Recreated TTL | HTTP |
|---|---:|---:|---:|---:|
| Category tree | 1,800 | Yes | 1,800 | 200 |
| Basket list | 600 | Yes | 600 | 200 |
| Basket detail | 600 | Yes | 600 | 200 |
| Product list | 300 | Yes | 300 | 200 |
| Product detail | 600 | Yes | 600 | 200 |
| Admin lookups | 1,800 | Yes | 1,800 | 200 |

Evidence: [phase6-ttl.tsv](./phase6-ttl.tsv) and [phase6-category-correction.txt](./phase6-category-correction.txt).

## Phase 7 — Invalidation

All test mutations were reverted.

- **Product:** warmed detail/list caches, changed `NameEn`, confirmed exact detail key deletion, product-list version rotation, DB re-query, recreated cache and new name. Old name was not returned.
- **Category:** warmed tree, changed category name, confirmed version rotation, DB re-query and new tree; restored name afterward.
- **Basket:** warmed detail/list, changed `IsActive`, confirmed `basket:1` deletion and list-version rotation, DB re-query and changed value; restored afterward.
- **Offer:** **not testable** because the application exposes no cached Offer read/mutation flow.

Version invalidation leaves the previous list key in Redis until its normal TTL. This avoids key scanning but temporarily retains orphaned generations.

Evidence: [phase7-invalidation.txt](./phase7-invalidation.txt).

## Phase 8 — Concurrent users

Representative warm category traffic:

| Concurrent users | Requests | Requests/sec | Mean ms | P95 ms | P99 ms | Failures |
|---:|---:|---:|---:|---:|---:|---:|
| 10 | 1,000 | 9,218.88 | 1.085 | 1.500 | 11.874 | 0 |
| 50 | 1,000 | 12,935.61 | 3.865 | 4.608 | 4.779 | 0 |
| 100 | 1,000 | 14,360.80 | 6.963 | 8.181 | 8.587 | 0 |
| 500 | 5,000 | 20,407.58 | 24.501 | 42.290 | 50.714 | 0 |

At 500 concurrency: three Redis clients, zero blocked clients, zero rejected connections. These are localhost results and must not be treated as internet-facing capacity figures. Evidence: [phase8-concurrency-summary.tsv](./phase8-concurrency-summary.tsv).

## Phase 9 and 10 — Restart, outage and recovery

Restart passed:

- Same API PID before/after: 27678.
- Cold cache rebuild after restart: 659 ms.
- Next warm request: 1.986 ms.
- Response remained identical.

Deliberate outage failed:

| Endpoint while Redis stopped | Result |
|---|---:|
| Categories | Client timeout after 20.002 s, HTTP 000 |
| Baskets | Client timeout after 20.003 s, HTTP 000 |
| Products | Client timeout after 20.006 s, HTTP 000 |

The API process stayed alive. After Redis restarted, all endpoints recovered with HTTP 200 without restarting ASP.NET Core. The `try/catch` fallback exists, but the underlying distributed-cache operation/reconnect path blocks far longer than the configured one-second timeouts; therefore fallback does not protect availability.

Evidence: [phase9-10-failure-recovery.txt](./phase9-10-failure-recovery.txt) and [phase10-deliberate-outage.txt](./phase10-deliberate-outage.txt).

## Phase 11 — PostgreSQL consistency

Warm cached responses were compared directly with PostgreSQL for:

- category tree;
- product list and product detail;
- basket list and basket detail;
- admin category, brand, unit, supplier, store and price-list lookups.

All selected IDs, names, active flags and counts matched. Evidence: [phase11-db-consistency.tsv](./phase11-db-consistency.tsv).

The invalidation tests additionally proved that updated values replaced old cached values for products, categories and baskets.

## Phase 13 — Performance benchmark

ApacheBench: 1,000 requests, concurrency 20, keep-alive, localhost.

| Endpoint | Cold single ms | Warm mean ms | Warm P95/P99 ms | Warm RPS | No-cache mean ms | No-cache P95/P99 ms | No-cache RPS |
|---|---:|---:|---:|---:|---:|---:|---:|
| Categories | 3.291 | 1.130 | 2 / 2 | 17,697.86 | 3.065 | 4 / 22 | 6,525.63 |
| Basket list | 36.521 | 1.195 | 2 / 3 | 16,734.16 | 4.248 | 6 / 21 | 4,707.92 |
| Basket detail | 30.205 | 0.990 | 1 / 4 | 20,211.82 | 5.437 | 8 / 11 | 3,678.46 |
| Product list | 17.395 | 2.820 | 5 / 20 | 7,093.31 | 4.061 | 5 / 10 | 4,924.46 |
| Product detail | 22.313 | 1.977 | 3 / 4 | 10,117.67 | 5.253 | 8 / 14 | 3,807.68 |
| Admin categories | 18.764 | 1.241 | 2 / 2 | 16,119.93 | 2.011 | 3 / 6 | 9,943.62 |
| Admin lookups | 19.652 | 1.302 | 2 / 4 | 15,357.68 | 4.492 | 6 / 7 | 4,452.38 |

Warm versus cold single-request latency improved by approximately 66%–97%. Product speedup is smaller because inventory is deliberately queried on every hit.

Full benchmark: [phase13-benchmark-summary.tsv](./phase13-benchmark-summary.tsv).

## Phase 14 — 15-minute stress

Traffic continuously mixed categories, basket list/detail and product list/detail at concurrency 50.

| Metric | Result |
|---|---:|
| Duration | 900 seconds |
| Completed requests | 14,655,000 |
| Failed requests | 0 |
| Redis commands | +23,448,329 |
| Redis cache hits | +23,448,007 |
| Redis misses | +55 |
| Rejected connections | 0 |
| Evictions | 0 |
| New Redis errors | 0 |
| Redis memory range | 1,444,512–1,452,848 bytes |
| Key count | Stable at 10 |
| Connected clients | Stable at 3 |
| API RSS range | 277,680–359,408 KB |
| Probe latency avg/min/max | 0.693 / 0.581 / 0.857 ms |
| Final API/Redis health | HTTP 200 / PONG |

No increasing latency, connection leak, key leak or monotonic memory growth was observed. Evidence: [phase14-stress-summary.txt](./phase14-stress-summary.txt) and [phase14-stress-samples.tsv](./phase14-stress-samples.tsv).

## Production readiness findings

### Critical/high

1. **Redis outage blocks requests for over 20 seconds.** Implement an application-level timeout/circuit breaker around cache operations, fail open immediately, and test it with Redis unreachable, DNS failure and packet blackhole—not only connection refusal.
2. **Unlimited memory plus `noeviction`.** Set an explicit memory budget and an intentional policy, normally `allkeys-lru` or `allkeys-lfu` for disposable cache data. Add memory alerts.
3. **No Production HA/failover proof.** Standalone Redis is a single point of failure. Use managed Redis/Sentinel/Cluster according to workload and test node failover.
4. **No Redis authentication or TLS.** Loopback binding protects this laptop only. Production requires private networking, ACL users, strong credentials, TLS where supported, and secret rotation.
5. **Secrets are stored in `appsettings.json`.** PostgreSQL passwords, JWT secret and seeded admin credentials must be moved to a secret manager/environment injection and rotated.

### Medium

6. **Product cache hits still query PostgreSQL.** This preserves inventory freshness but limits database offload. Separate static product metadata from short-lived inventory cache, or document the hybrid SLA.
7. **Product-list JSON is not byte-stable (`0.0` versus `0`).** Use a stable response DTO/number converter or test semantically rather than relying on byte-level ETags/hashes.
8. **No cache stampede protection.** A 100-concurrent cold-key test did not reproduce duplicate DB queries locally, but no distributed single-flight/lock exists. Add probabilistic early refresh or distributed locking for expensive keys.
9. **Version-key invalidation leaves old generations until TTL.** This is acceptable at current TTL/size but must be budgeted under high mutation/cardinality.
10. **Version keys live for 365 days.** They are tiny, but deleted feature keys can persist for a year. Use lifecycle/version namespace policy.
11. **No compression.** Current values are only 0.9–2.1 KB, so compression would currently cost more CPU than it saves. Reassess if payloads grow above several KB.
12. **Health endpoint opens a new `ConnectionMultiplexer`.** Reuse a singleton connection for health checks to avoid connection churn under monitoring.
13. **Stale Hangfire recurring job references a missing type.** Remove/migrate the recurring job before Production.
14. **Known high-severity AutoMapper 12.0.1 advisory.** Upgrade or assess/mitigate before release.

### Positive architecture observations

- Consistent `rotinio:` instance prefix and readable key namespaces.
- Filter values are hashed, preventing oversized keys.
- Detail keys are explicitly deleted; list keys use distributed generation versions and avoid unsafe key scans.
- Serialization corruption was injected manually; the endpoint logged a warning, queried PostgreSQL, returned HTTP 200 and repaired the cached JSON.
- Redis connections are pooled: only three clients remained during heavy concurrency/stress.
- Cache exceptions are logged and the API recovers automatically once Redis returns, although outage latency must be fixed.

## Required release gates

1. Add and prove a sub-second fail-open circuit breaker for every Redis operation.
2. Configure Production `maxmemory`, eviction policy, ACL/TLS and monitoring.
3. Deploy/test Redis HA and automated failover.
4. Move and rotate all committed secrets.
5. Fix or explicitly accept the product response-format inconsistency.
6. Remove the stale Hangfire recurring job and upgrade the vulnerable dependency.
7. Repeat failure, benchmark and 15-minute stress tests against a Production-like remote topology with realistic network latency and dataset cardinality.

## Final answer

**Can this Redis implementation safely be deployed to Production now? No.**

The cache works and performs well under healthy local conditions, but Redis unavailability currently turns cached routes into 20+ second timeouts. Combined with unlimited memory, `noeviction`, no HA, and absent Redis security, this fails Production availability and operational-safety requirements.
