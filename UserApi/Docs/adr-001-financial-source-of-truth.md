# ADR-001: Financial source of truth and mutation boundaries

- Status: Accepted
- Date: 2026-07-30
- Scope: `CustomerOrder`, `PaymentIntent`, `PaymentAttempt`,
  `PaymentTransaction`, `OrderRefund`, `Wallet`, `WalletLedgerEntry`,
  and `OutboxMessage`

## Decision

The immutable pricing snapshot on `CustomerOrder` is the source of truth for
the payable amount and currency. A `PaymentIntent` copies that snapshot and a
`PaymentAttempt` and `PaymentTransaction` must match the intent exactly.
PostgreSQL triggers reject cross-order, cross-user, cross-wallet, amount, and
currency mismatches.

`PaymentTransaction.Amount` is the settled amount.
`PaymentTransaction.EffectiveRefundAmount` is the sum of refunds in
`Requested`, `Processing`, or `Completed` status.
`PaymentTransaction.RefundedAmount` is the sum of `Completed` refunds only.
Both counters are maintained atomically by the `OrderRefunds` trigger; callers
cannot update them directly.

`WalletLedgerEntries` is the source of truth for wallet movements.
Inserting a validated ledger entry atomically changes `Wallet.Balance` and
sets `BalanceAfter`. Direct balance updates and ledger update/delete operations
are rejected. A non-zero balance on a newly inserted wallet produces a
database-created opening entry.

`OrderStatusHistory`, the financial entities above, and outbox records are
written in the same application transaction. Outbox delivery may be retried,
but its idempotency key prevents a second business effect.

## Invariants

- Intent, attempt, transaction, order, wallet, and user identify one financial
  graph.
- Amount and currency agree from the order snapshot through settlement.
- Effective refunds never exceed the settled payment.
- A payment has at most one wallet debit and a refund at most one wallet credit.
- Wallet balance equals signed ledger movements.
- Settled payment identity, completed refund identity, and ledger history are
  immutable.

## Operations

Run
`UserApi/Database/Reconciliation/financial-reconciliation.sql` with a
read-only account. Any returned row is a release blocker. The script reports
only; it never repairs data.
