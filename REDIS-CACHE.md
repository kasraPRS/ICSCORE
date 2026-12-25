# Redis Production Runbook

PostgreSQL remains ICSCORE's system of record. Redis is split into two logical roles:

| Role | Data | Outage behavior | Required policy |
|---|---|---|---|
| Cache | Catalog and public Service Area structures | Fail open to PostgreSQL | `allkeys-lfu`; persistence optional |
| Coordination | OTP rate limits and SignalR backplane | OTP fails closed; realtime fan-out degrades | `noeviction`; AOF `everysec`; RDB; HA |

Use separate managed Redis deployments whenever possible. The application accepts a dedicated coordination endpoint and falls back to the cache endpoint only when `Redis__CoordinationConnectionString` is empty.

## Required production topology

- Private network only; no public Redis port.
- TLS for clients, replication and Sentinel traffic.
- One primary, at least two replicas, and three Sentinels in three independent failure domains, or a managed equivalent with automatic failover.
- Coordination persistence: `appendonly yes`, `appendfsync everysec`, periodic RDB, and an off-host backup.
- Cache policy: `allkeys-lfu`. Coordination policy: `noeviction` with enough headroom to avoid write failures.
- SignalR Redis must be in the same datacenter/region as the API instances. The load balancer must use sticky sessions.

Three Redis processes on one host are suitable only for local acceptance testing; they are not production HA.

## Application configuration

Supply values through the deployment secret store. Do not commit them.

```text
Redis__Enabled=true
Redis__ConnectionString=<TLS cache endpoint with user/password>
Redis__CoordinationConnectionString=<TLS Sentinel/managed coordination endpoint>
Redis__KeyPrefix=icscore
Redis__RequireTls=true
Redis__RequireAclUser=true
Redis__TlsCaCertificatePath=<optional private CA PEM path>
```

A Sentinel connection string uses all Sentinel endpoints and the primary service name:

```text
sentinel-a:26379,sentinel-b:26379,sentinel-c:26379,serviceName=icscore-coordination,ssl=true,sslHost=redis.internal,user=icscore-api,password=<secret>,abortConnect=false
```

The key namespace is `icscore:{environment}:...`; raw phone numbers, tokens, coordinates and other sensitive values must never appear in keys or logs.

Production configuration refuses startup when TLS or a named, non-default ACL user is missing. One lazy `ConnectionMultiplexer` is shared per configured endpoint. Cache and coordination use separate multiplexers only when their endpoints differ.

## ACL model

Disable the `default` user. The application user must be limited to `icscore:{environment}:*` keys and channels. It needs connection, read/write, Pub/Sub, `ROLE`, `EVAL`, `EVALSHA`, and `SCRIPT LOAD`; it must not receive administrative or dangerous commands.

Use separate internal users for replication, Sentinel control, monitoring and backup. Sentinel-to-Sentinel authentication must set `sentinel-user` and `sentinel-pass`. Never reuse the application credential for administration.

## Mandatory acceptance test

On macOS/Homebrew or Linux with Redis TLS support, run:

```bash
./ops/redis/production-acceptance.sh
```

The harness generates ephemeral credentials and certificates, then executes all of the following without Docker:

1. Starts an independent TLS cache with `allkeys-lfu` and persistence disabled.
2. Starts a TLS coordination primary, two replicas and three authenticated Sentinels.
3. Disables the default ACL user and verifies a namespace-limited application user.
4. Executes a 20,000-request concurrent cache load probe.
5. Creates an RDB backup and restores it into an isolated Redis process.
6. Terminates the primary and waits for Sentinel quorum, promotion and replica recovery.
7. Runs the complete Release test suite against the post-failover topology.
8. Proves two independent API hosts deliver SignalR messages through the backplane.
9. Verifies distributed rate limiting, `evicted_keys=0`, `rejected_connections=0`, AOF and eviction policies.
10. Fails when any test is failed or skipped.

Evidence is written to `TestResults/redis-production-acceptance/`. Ephemeral secrets and private keys are removed when the harness exits.

Before go-live, run the same drill against the real managed/staged infrastructure in independent failure domains and set the load volume to at least twice the forecast peak. The local harness cannot prove cloud networking, managed-service failover, off-host backup retention or production capacity.

Override the local load count with `REDIS_ACCEPTANCE_LOAD_REQUESTS=<count>`; the default is 20,000 operations.

## Health and monitoring

- `/health/live` does not depend on Redis.
- `/health/ready` reports `redis-cache` and `redis-coordination` separately.
- `/api/admin/cache/health` performs cache read/write/delete and reports coordination reachability without exposing endpoints or credentials.
- `/api/admin/observability/redis` exposes application hit/miss/failure/fallback/rate-limit/circuit metrics.
- Deploy a Redis exporter or managed-service integration for `used_memory`, headroom, fragmentation, evictions, rejected connections, command latency, replication lag and AOF/RDB status.
- Import `ops/redis/prometheus-alerts.yml` and adapt metric names to the selected exporter.

Any coordination eviction, rejected connection, broken replica link, AOF error or sustained p99 command latency above the agreed SLO is a release blocker.

## Outage procedure

1. Confirm PostgreSQL readiness and application error rate before changing Redis.
2. Check Sentinel/managed failover state, current primary, replica count and replication lag.
3. Cache outage: keep traffic flowing; watch PostgreSQL saturation and cache fallback/circuit metrics.
4. Coordination outage: OTP must remain fail-closed. Do not disable the limit to restore availability. SignalR messages are not durable; critical events must be recovered from Outbox/PostgreSQL and clients must reconnect/reload state.
5. After recovery, verify both Redis health entries, two-host SignalR delivery, distributed OTP counters, zero evictions and zero rejected connections.
6. Record the incident timeline, lost non-durable realtime window and recovery evidence.

## Backup and restore

- Store RDB/AOF backups outside the Redis host and failure domain.
- Encrypt backups and apply retention/access controls.
- Restore into an isolated instance first; verify ACL/TLS, key count, persistence status and representative coordination markers.
- Never point production clients at a restored instance until replication and Sentinel/managed failover are healthy.
- Repeat restore drills on a schedule; an untested backup does not satisfy readiness.

## Credential rotation

Committed runtime secrets were removed from current configuration, but removing values does not invalidate credentials or erase them from Git history. Rotate Redis ACL passwords, database credentials, JWT signing material, seed accounts, fulfillment credentials and fingerprint keys in their owning systems. Deploy consumers, revoke old values, and verify audit logs. History rewriting requires coordinated repository-owner approval and is separate from rotation.
