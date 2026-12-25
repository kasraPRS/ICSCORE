# Redis Usage Matrix

PostgreSQL remains the only system of record. `Implemented` means the repository contains the behavior; it does not by itself prove a production cluster or multi-instance deployment.

| Module / use case | Decision | Key shape | TTL | Invalidation | Stale-data risk and outage behavior | Metrics |
|---|---|---|---|---|---|---|
| Catalog category tree | Implemented | `icscore:{env}:catalog:category-tree:public:{version}:v1` | 30 min + jitter | Version rotation after category writes | Public labels may be briefly stale; PostgreSQL fallback | hit/miss/set/failure/fallback/latency |
| Catalog product structure | Implemented | `icscore:{env}:catalog:product:public:{id}:v1` | 10 min + jitter | Exact delete plus list-version rotation | Price and available inventory are refreshed from PostgreSQL on every cache hit | same |
| Catalog product lists | Implemented | `icscore:{env}:catalog:products-list:public:{version}:...:v1` | 5 min + jitter | Version rotation | Cached structure only; price and available quantity are refreshed before response | same |
| Basket definitions/list | Implemented, limited | `icscore:{env}:basket:list:public:{version}:...:v1` | 10 min + jitter | Exact/list version invalidation | Basket detail containing calculated pricing is deliberately not cached | same |
| Delivery public service-area lookup | Implemented | `icscore:{env}:delivery:service-area-lookup:public:{version}:{requestHash}:v1` | 30 sec + jitter | Version rotation after committed create/update/geometry/activation/delete | Coordinates are hashed, custom-time lookups bypass cache, and final checkout validation always uses PostgreSQL/PostGIS | same |
| Identity OTP generation/verification rate limit | Implemented | `icscore:{env}:identity:rate-limit:{purpose}:{subjectHash}:v1` | 60 sec configurable | Natural expiry | Redis outage denies OTP requests by default (`RateLimitFailClosedOnRedisFailure=true`); operators may explicitly opt into a non-global per-instance fallback only after accepting the abuse risk | allowed/denied/failure/fallback |
| OTP state and attempts | Keep in PostgreSQL | none | DB expiry is 5 min | Atomic consume/update | Existing PostgreSQL implementation provides hashed OTP, attempt bounds, single-use and concurrency safety; duplicating authority in Redis would weaken correctness | existing auth metrics/logs |
| Auth lockout/captcha challenge | Review required | proposed hashed identity scope | short | expiry/revocation | Introduce only with a concrete flow and abuse model | rate decisions |
| Token/session revocation | Keep in PostgreSQL | none | session lifetime | DB transaction | Durable security/audit state must not disappear on Redis flush | auth session metrics |
| Pricing | Do not cache final values | none | none | none | Quotes, discounts and checkout totals always come from PostgreSQL pricing rules | existing domain metrics |
| Inventory | Do not cache decisions | none | none | none | Reservation and oversell protection remain database-enforced; display quantity is refreshed on cache hits | existing inventory tests |
| Ordering | Do not cache state | none | none | none | Order state/history remain database-enforced and audited | order transition metrics |
| Payment / Wallet | Do not cache authority | none | none | none | Payment state, wallet balance and ledger are financial source-of-record data | payment/refund metrics |
| Fulfillment | Do not cache workflow state | none | none | none | Durable state and retry semantics remain Outbox/PostgreSQL based | outbox metrics |
| Notification persistence | Keep in PostgreSQL | none | none | none | Notification requests remain durable | existing notification tests |
| SignalR cross-instance fan-out | Implemented/configurable | channel prefix `icscore:{env}:signalr:backplane:channel:notification:v1` | pub/sub | none | API remains available when Redis fails; cross-instance realtime delivery is degraded | connection failure/restoration logs and Redis failure counter |
| Reporting dashboards | Review required | proposed query/version key | short | explicit recompute/version | Only non-financial, stale-tolerant dashboards qualify | hit ratio and age |
| Hangfire coordination/storage | Keep in PostgreSQL | none | none | DB lifecycle | Existing PostgreSQL Hangfire storage is already durable; adding Redis would create a second job authority | Hangfire metrics |
| Outbox / Inbox | Keep in PostgreSQL | none | none | transactional lifecycle | Must remain atomic with business transactions | outbox metrics |
| Idempotency coordination | Review required | proposed request hash | request-specific | expiry + durable result check | Redis may accelerate coordination but cannot replace durable uniqueness | contention/fallback |
| Distributed locks | Not implemented | none | none | none | No proven use case justifies lock ownership/fencing complexity | n/a |

## Data deliberately excluded

Wallet ledger, wallet balance, payment status, order state/history, inventory reservation, final pricing/discounts, Outbox/Inbox state, raw OTPs, passwords, access/refresh tokens, PAN/CVV2, raw coordinates and authorization decisions are never Redis authorities.
