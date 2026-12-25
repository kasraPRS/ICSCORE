# 07 Financial

Status: Partially Covered / Not Ready.

Changes already made:

- `CardRepository.GetCardsByUserEmailAsync` no longer throws `NotImplementedException`.
- `CardService.CheckCardPrefixAsync` handles invalid short input without raw exceptions.
- `CardDetailService` normalizes card numbers before storage and duplicate checks.
- `CardDetailService` no longer persists CVV2 from create/update requests.
- CardDetail responses now mask card numbers and return empty CVV2.
- CardDetail update now enforces ownership, card prefix validation, and duplicate normalized-card rejection.
- Wallet debit during order payment now uses a PostgreSQL conditional update inside the payment transaction instead of relying on an in-memory balance check.
- Repeated payment calls for an already-paid order no longer enqueue duplicate fulfillment outbox messages when one already exists.
- Concurrent payment retry now rechecks the order after a failed conditional debit and returns idempotent success if the order was already paid by another request, instead of surfacing a false `INSUFFICIENT_BALANCE`.

Tests added:

- Card prefix happy path.
- Card prefix invalid short input.
- Valid CardDetail create normalizes and masks card data and does not persist CVV2.
- Duplicate normalized CardDetail create is rejected.
- CardDetail list returns masked card numbers without CVV2.
- CardDetail update rejects another user's card.
- CardDetail update rejects duplicate normalized cards.
- Concurrent payment attempts against a wallet with one payment amount are idempotent: wallet balance is debited once and only one fulfillment outbox message exists.

Blocked / deferred:

- `TransactionController` remains inactive because the controller, `TransactionLog` entity, and `ApiDbContext.TransactionLogs` are commented out. The old commented code also references card balance fields that are not active on `CardDetail`. Reactivating it would invent a financial contract and risk unsafe balance behavior, so this must wait for a product/ledger decision.

Remaining gaps:

- `TransactionController` is commented out and needs product decision.
- General wallet credit/debit APIs, ledger model, and broader idempotency-key contract.
- Ledger/audit model review.
- Refund linkage beyond order state tests.
- Card delete remains a physical delete; whether card removal needs soft-delete/audit requires a product/security decision.
