\set ON_ERROR_STOP on

DO $$
BEGIN
    IF current_database() <> 'ICSCOREFinanceBenchmark' THEN
        RAISE EXCEPTION
            'Refusing benchmark seed on database %. Expected ICSCOREFinanceBenchmark.',
            current_database();
    END IF;

    IF EXISTS (
        SELECT 1
        FROM "AspNetUsers"
        WHERE "Id" LIKE 'benchmark-user-%'
    ) THEN
        RAISE EXCEPTION
            'Benchmark fixture already exists. Recreate the dedicated benchmark database first.';
    END IF;
END
$$;

INSERT INTO "AspNetUsers" (
    "Id", "UserName", "NormalizedUserName", "Email", "NormalizedEmail",
    "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled",
    "LockoutEnabled", "AccessFailedCount")
SELECT
    'benchmark-user-' || n,
    'benchmark-user-' || n,
    'BENCHMARK-USER-' || n,
    'benchmark-' || n || '@example.test',
    'BENCHMARK-' || n || '@EXAMPLE.TEST',
    false, false, false, false, 0
FROM generate_series(1, 100) AS n;

INSERT INTO "Wallets" ("Id", "Balance", "UserId")
SELECT 'benchmark-wallet-' || n, 1000000, 'benchmark-user-' || n
FROM generate_series(1, 100) AS n;

INSERT INTO "WalletLedgerEntries" (
    "WalletId", "UserId", "Direction", "Amount", "BalanceAfter", "Currency",
    "EntryType", "ReferenceType", "ReferenceId", "IdempotencyKey", "CreatedAtUtc")
SELECT
    'benchmark-wallet-' || (((n - 1) % 100) + 1),
    'benchmark-user-' || (((n - 1) % 100) + 1),
    CASE WHEN n % 2 = 0 THEN 1 ELSE 2 END,
    100,
    1000000,
    'IRR',
    CASE WHEN n % 2 = 0 THEN 'OrderPayment' ELSE 'Refund' END,
    'Benchmark',
    n::text,
    'benchmark-ledger-' || n,
    NOW() - (n || ' milliseconds')::interval
FROM generate_series(1, 100000) AS n;

INSERT INTO "AuthSessions" (
    "AuthSessionId", "FamilyId", "UserId", "RefreshTokenHash", "TokenVersion",
    "CreatedAtUtc", "ExpiresAtUtc")
SELECT
    gen_random_uuid(),
    gen_random_uuid(),
    'benchmark-user-' || (((n - 1) % 100) + 1),
    md5('benchmark-auth-a-' || n) || md5('benchmark-auth-b-' || n),
    1,
    NOW() - (n || ' milliseconds')::interval,
    NOW() + interval '30 days'
FROM generate_series(1, 100000) AS n;

ANALYZE "WalletLedgerEntries";
ANALYZE "AuthSessions";
