# ADR: Redis as Shared Cache, Coordination, and SignalR Backplane — Not System of Record

## Context

ICSCORE must support multiple API instances while preserving PostgreSQL transaction, audit and concurrency guarantees. The repository previously used `IDistributedCache` for selected Catalog/Basket reads, but lacked a shared connection abstraction, safe key namespace, stampede control, distributed rate limiting, Redis health/telemetry and a SignalR backplane.

## Decision

Redis is an optional shared acceleration and coordination dependency. PostgreSQL remains the only system of record. `IRedisConnectionProvider` owns one lazy `ConnectionMultiplexer` per configured endpoint. Cache operations use `Redis:ConnectionString`; OTP rate limiting and the SignalR backplane use `Redis:CoordinationConnectionString`. When both strings identify the same endpoint, the provider reuses one multiplexer.

The application uses cache-aside with bounded TTL, jitter, per-instance single-flight protection, version-key invalidation and a short application deadline. Failures open a short circuit and fall back to PostgreSQL. Cache keys are qualified as:

```text
icscore:{environment}:{module}:{entity}:{scope}:{id}:v1
```

Sensitive identifiers and coordinates are SHA-256 scoped before entering a key. Logs include only a key fingerprint, never the key or value.

## Redis use cases

- Public Catalog/category/product structure.
- Public Basket definition lists; price-bearing Basket details are excluded.
- Short-lived public Service Area lookup results using hashed inputs.
- Distributed fixed-window limits for OTP generation and verification.
- SignalR cross-instance pub/sub backplane.

## Deliberately outside Redis

Financial records, order lifecycle, inventory reservations, final quotes, OTP authority, auth sessions, Outbox/Inbox, Hangfire storage and notification persistence remain in PostgreSQL. Redis is not used for distributed locks because no fencing-safe use case has been demonstrated.

## TTL and invalidation

- Category tree: 30 minutes.
- Product detail: 10 minutes; live price/inventory are refreshed before response.
- Product list: 5 minutes; live price/inventory are refreshed before response.
- Basket definition list: 10 minutes; calculated detail is never cached.
- Service Area public lookup: 30 seconds; final checkout validation bypasses cache.
- OTP rate-limit window: 60 seconds by default.

TTL jitter is configurable from 0–50%. Catalog and Delivery writes rotate namespace versions only after the database operation commits. Exact entity keys are also removed where applicable.

## Outage behavior

- Cache reads become misses and execute the PostgreSQL factory.
- Cache writes/removes fail open when fallback is enabled.
- OTP rate limiting fails closed by default when an enabled Redis dependency fails, preserving the security boundary at the cost of OTP availability. A per-instance fallback is opt-in and is not globally conservative in a multi-instance deployment.
- Liveness remains healthy.
- Readiness returns `Degraded` with HTTP 200 when PostgreSQL is healthy and Redis fallback is active; it returns 503 only when a required dependency lacks fallback.
- SignalR remains usable within an instance, but cross-instance delivery is not guaranteed.

## Security constraints

- Connection strings are supplied through `Redis__ConnectionString` and `Redis__CoordinationConnectionString`; no secret is committed.
- Production startup validation requires TLS and a named, non-default ACL user.
- A private CA can be supplied through `Redis__TlsCaCertificatePath` without disabling certificate validation.
- Raw phone numbers, user identifiers, coordinates, OTPs and tokens are not Redis keys or log fields.
- JSON serialization uses `System.Text.Json` without runtime type metadata.
- The previous client-invokable hub method that broadcast an OTP to all clients is removed; the hub requires authentication and server publishers must target an authenticated user/group through `IHubContext`.

## Observability

Application metrics cover cache hits, misses, sets, removals, failures, fallbacks, latency, circuit state and rate-limit decisions. Health endpoints report cache and coordination independently without exposing endpoints or credentials. Redis memory, eviction, client, persistence and replication metrics are collected from Redis/managed-service telemetry or an exporter. Repository alert rules cover memory headroom, eviction, rejected connections, replication, persistence and command latency.

## Alternatives considered

- `IDistributedCache` alone: rejected because it does not cover rate limiting, shared connection health or SignalR.
- Redis as Basket/OTP primary storage: rejected because current PostgreSQL durability and atomic consumption rules are stronger and auditable.
- Redis-backed Hangfire: rejected because PostgreSQL is already the durable job store.
- Distributed Redis locks: rejected until a fencing-token use case is proven.

## Consequences

Read-heavy public endpoints reduce repeated structural queries and multiple instances share rate-limit/cache state. Redis remains operationally optional for core API correctness. During an outage latency and PostgreSQL load increase, rate limiting becomes per-instance and realtime fan-out degrades.

## Rollback strategy

Set `Redis__Enabled=false` and deploy. DI selects `NullCacheService`, rate limiting uses the explicitly non-distributed local mode, SignalR backplane registration is omitted, and PostgreSQL behavior remains authoritative. When Redis is enabled but unavailable, OTP rate limiting fails closed by default. No database migration is introduced.

## Deployment prerequisites

1. Provision separate cache and coordination Redis services when possible. Coordination requires TLS, ACL, `noeviction`, AOF/RDB and automatic failover.
2. Supply `Redis__Enabled=true`, both connection strings and any private CA path from the secret store.
3. Use distinct environment namespaces and verify `/health/ready` reports Redis healthy.
4. Run `./ops/redis/production-acceptance.sh`; failures and skips are forbidden.
5. Repeat failover, restore, two-API SignalR and double-peak load tests against staged production infrastructure before go-live.
