\set user_number random(1, 100)
SELECT
    "WalletLedgerEntryId",
    "Direction",
    "Amount",
    "BalanceAfter",
    "Currency",
    "EntryType",
    "ReferenceType",
    "ReferenceId",
    "CreatedAtUtc"
FROM "WalletLedgerEntries"
WHERE "UserId" = 'benchmark-user-' || :user_number::text
ORDER BY "WalletLedgerEntryId" DESC
LIMIT 50;
