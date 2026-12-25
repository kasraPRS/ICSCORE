\set ON_ERROR_STOP on

BEGIN;

INSERT INTO "AspNetUsers" (
    "Id",
    "UserName",
    "NormalizedUserName",
    "Email",
    "NormalizedEmail",
    "EmailConfirmed",
    "PhoneNumberConfirmed",
    "TwoFactorEnabled",
    "LockoutEnabled",
    "AccessFailedCount")
VALUES (
    'performance-probe-user',
    'performance-probe@example.com',
    'PERFORMANCE-PROBE@EXAMPLE.COM',
    'performance-probe@example.com',
    'PERFORMANCE-PROBE@EXAMPLE.COM',
    false,
    false,
    false,
    false,
    0)
ON CONFLICT ("Id") DO NOTHING;

INSERT INTO "CustomerOrders" (
    "UserId",
    "ReceiverName",
    "ReceiverLastName",
    "ReceiverCellNumber",
    "ReceiverAddress",
    "ReceiverZipCode",
    "GeoNameId",
    "HasPod",
    "Status",
    "TotalValue",
    "FulfillmentTrackingCode",
    "FulfillmentState",
    "CreatedAt",
    "LastFulfillmentSyncAt",
    "TotalAmount",
    "PaymentStatus")
SELECT
    CASE WHEN series <= 1000 THEN 'performance-probe-user' ELSE NULL END,
    'Performance',
    'Probe',
    '09120000000',
    'Plan-only transaction',
    '1234567890',
    'performance',
    false,
    2,
    1000,
    'PERF-' || series,
    'PROCESSING',
    CURRENT_TIMESTAMP - (series || ' seconds')::interval,
    CURRENT_TIMESTAMP - ((series * 2) || ' seconds')::interval,
    1000,
    'Paid'
FROM generate_series(1, 20000) AS series;

INSERT INTO "OutboxMessages" (
    "Id",
    "EventId",
    "EventType",
    "Producer",
    "AggregateType",
    "AggregateId",
    "Destination",
    "PayloadJson",
    "ContentType",
    "SchemaVersion",
    "Status",
    "Priority",
    "OccurredAtUtc",
    "CreatedAtUtc",
    "AvailableAtUtc",
    "AttemptCount",
    "MaxAttempts")
SELECT
    gen_random_uuid(),
    gen_random_uuid(),
    'performance.probe.v1',
    'performance-probe',
    'CustomerOrder',
    series::text,
    'performance-probe',
    '{}'::jsonb,
    'application/json',
    1,
    0,
    series % 5,
    CURRENT_TIMESTAMP - (series || ' seconds')::interval,
    CURRENT_TIMESTAMP - (series || ' seconds')::interval,
    CURRENT_TIMESTAMP - interval '1 minute',
    0,
    8
FROM generate_series(1, 10000) AS series;

ANALYZE "CustomerOrders";
ANALYZE "OutboxMessages";

\echo '--- customer keyset list'
EXPLAIN (ANALYZE, BUFFERS)
SELECT "CustomerOrderId", "CreatedAt"
FROM "CustomerOrders"
WHERE "UserId" = 'performance-probe-user'
  AND (
      "CreatedAt" < CURRENT_TIMESTAMP
      OR ("CreatedAt" = CURRENT_TIMESTAMP AND "CustomerOrderId" < 2147483647)
  )
ORDER BY "CreatedAt" DESC, "CustomerOrderId" DESC
LIMIT 50;

\echo '--- admin order keyset list'
EXPLAIN (ANALYZE, BUFFERS)
SELECT "CustomerOrderId", "CreatedAt"
FROM "CustomerOrders"
ORDER BY "CreatedAt" DESC, "CustomerOrderId" DESC
LIMIT 50;

\echo '--- fulfillment sync'
EXPLAIN (ANALYZE, BUFFERS)
SELECT "CustomerOrderId"
FROM "CustomerOrders"
WHERE "FulfillmentTrackingCode" IS NOT NULL
  AND "FulfillmentState" <> 'DELIVERED'
  AND "FulfillmentState" <> 'CANCELED'
ORDER BY COALESCE("LastFulfillmentSyncAt", "CreatedAt"), "CustomerOrderId"
LIMIT 50;

\echo '--- outbox pending'
EXPLAIN (ANALYZE, BUFFERS)
SELECT "Id"
FROM "OutboxMessages"
WHERE "Status" = 0
  AND "AvailableAtUtc" <= CURRENT_TIMESTAMP
ORDER BY "AvailableAtUtc", "Priority", "CreatedAtUtc", "Id"
LIMIT 50;

ROLLBACK;
