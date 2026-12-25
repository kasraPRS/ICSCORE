-- Read-only financial reconciliation.
-- A healthy database returns zero rows.

WITH wallet_ledger AS (
    SELECT
        w."Id" AS entity_id,
        w."Balance" AS stored_amount,
        COALESCE(SUM(
            CASE l."Direction"
                WHEN 2 THEN l."Amount"
                ELSE -l."Amount"
            END), 0) AS derived_amount
    FROM "Wallets" AS w
    LEFT JOIN "WalletLedgerEntries" AS l ON l."WalletId" = w."Id"
    GROUP BY w."Id", w."Balance"
),
payment_refunds AS (
    SELECT
        p."PaymentTransactionId"::text AS entity_id,
        p."RefundedAmount" AS stored_completed,
        p."EffectiveRefundAmount" AS stored_effective,
        COALESCE(SUM(r."Amount") FILTER (WHERE r."Status" = 3), 0) AS derived_completed,
        COALESCE(SUM(r."Amount") FILTER (WHERE r."Status" IN (1, 2, 3)), 0) AS derived_effective
    FROM "PaymentTransactions" AS p
    LEFT JOIN "OrderRefunds" AS r
      ON r."PaymentTransactionId" = p."PaymentTransactionId"
    GROUP BY
        p."PaymentTransactionId",
        p."RefundedAmount",
        p."EffectiveRefundAmount"
),
payment_graph AS (
    SELECT
        p."PaymentTransactionId"::text AS entity_id
    FROM "PaymentTransactions" AS p
    LEFT JOIN "PaymentIntents" AS i
      ON i."PaymentIntentId" = p."PaymentIntentId"
    LEFT JOIN "PaymentAttempts" AS a
      ON a."PaymentAttemptId" = p."PaymentAttemptId"
    LEFT JOIN "CustomerOrders" AS o
      ON o."CustomerOrderId" = p."OrderId"
    LEFT JOIN "Wallets" AS w
      ON w."Id" = p."WalletId"
    WHERE i."PaymentIntentId" IS NULL
       OR a."PaymentAttemptId" IS NULL
       OR o."CustomerOrderId" IS NULL
       OR w."Id" IS NULL
       OR a."PaymentIntentId" <> i."PaymentIntentId"
       OR p."OrderId" <> i."OrderId"
       OR p."UserId" IS DISTINCT FROM i."UserId"
       OR p."UserId" IS DISTINCT FROM o."UserId"
       OR p."UserId" IS DISTINCT FROM w."UserId"
       OR p."Amount" IS DISTINCT FROM i."Amount"
       OR p."Amount" IS DISTINCT FROM a."Amount"
       OR p."Amount" IS DISTINCT FROM CASE
            WHEN o."GrandTotal" > 0 THEN o."GrandTotal"
            ELSE o."TotalAmount"
          END
       OR p."Currency" IS DISTINCT FROM i."Currency"
       OR p."Currency" IS DISTINCT FROM a."Currency"
       OR p."Currency" IS DISTINCT FROM o."Currency"
),
ledger_graph AS (
    SELECT
        l."WalletLedgerEntryId"::text AS entity_id
    FROM "WalletLedgerEntries" AS l
    LEFT JOIN "Wallets" AS w ON w."Id" = l."WalletId"
    LEFT JOIN "PaymentTransactions" AS p
      ON p."PaymentTransactionId" = l."PaymentTransactionId"
    LEFT JOIN "OrderRefunds" AS r
      ON r."OrderRefundId" = l."OrderRefundId"
    WHERE w."Id" IS NULL
       OR l."UserId" IS DISTINCT FROM w."UserId"
       OR (l."EntryType" <> 'OpeningBalance' AND p."PaymentTransactionId" IS NULL)
       OR (p."PaymentTransactionId" IS NOT NULL AND (
            l."WalletId" IS DISTINCT FROM p."WalletId"
            OR l."UserId" IS DISTINCT FROM p."UserId"
            OR l."Currency" IS DISTINCT FROM p."Currency"))
       OR (r."OrderRefundId" IS NOT NULL AND (
            l."OrderRefundId" IS NULL
            OR r."PaymentTransactionId" IS DISTINCT FROM l."PaymentTransactionId"
            OR r."Currency" IS DISTINCT FROM l."Currency"))
)
SELECT
    'WALLET_LEDGER_MISMATCH' AS check_code,
    entity_id,
    format('stored=%s derived=%s', stored_amount, derived_amount) AS detail
FROM wallet_ledger
WHERE stored_amount <> derived_amount

UNION ALL

SELECT
    'PAYMENT_REFUND_MISMATCH',
    entity_id,
    format(
        'completed stored=%s derived=%s; effective stored=%s derived=%s',
        stored_completed,
        derived_completed,
        stored_effective,
        derived_effective)
FROM payment_refunds
WHERE stored_completed <> derived_completed
   OR stored_effective <> derived_effective

UNION ALL

SELECT
    'PAYMENT_GRAPH_MISMATCH',
    entity_id,
    'order/intent/attempt/wallet/user/amount/currency mismatch'
FROM payment_graph

UNION ALL

SELECT
    'LEDGER_GRAPH_MISMATCH',
    entity_id,
    'wallet/payment/refund/user/currency mismatch'
FROM ledger_graph

ORDER BY check_code, entity_id;
