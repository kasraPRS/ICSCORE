# Operational query-plan evidence

Date: 2026-07-30

Database: PostgreSQL 17.10, disposable `ICSCOREServiceAreaTests`

Dataset: 20,000 customer orders and 10,000 pending outbox messages

Command:

```bash
psql -p 5433 -d ICSCOREServiceAreaTests \
  -f UserApi/Database/Performance/operational-query-plans.sql
```

The script wraps all probe data in a transaction and rolls it back. Results from
the recorded run:

| Path | Index | Actual rows | Rows removed | Execution | Buffers |
|---|---|---:|---:|---:|---|
| Customer-order keyset page | `IX_CustomerOrders_User_CreatedAt_Id` | 50 | 0 | 0.026 ms | shared hit=4 |
| Admin-order keyset page | `IX_CustomerOrders_CreatedAt_Id` | 50 | 0 | 0.036 ms | shared hit=4 |
| Fulfillment sync | `IX_CustomerOrders_FulfillmentSync` | 50 | 0 | 0.054 ms | shared hit=5 |
| Pending outbox | `IX_OutboxMessages_PendingDispatch` | 50 | 0 | 0.033 ms | shared hit=10 |

All four probes used an index scan or index-only scan. No sequential scan remained
for these predicates at this dataset size. The figures are local evidence, not a
production latency SLO: production-like hardware, table bloat, cache temperature,
tenant distribution, and the employer audit's exact row volume remain to be
verified on a sanitized production clone.

Indexes are created with `CREATE INDEX CONCURRENTLY IF NOT EXISTS`. A failed
concurrent build may leave an invalid index; the release operator must detect it
with `pg_index.indisvalid`, drop that exact invalid index concurrently, and rerun
the forward migration.
