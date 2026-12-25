# ADR-002: Fulfillment delivery semantics

Status: Accepted — 2026-07-30

Current checkout registers paid orders inside ICSCORE. Existing registration outbox events are handled locally.

## Decision

Exactly-once execution of an external side effect cannot be guaranteed without cooperation from the receiver. ICSCORE therefore uses at-least-once outbox delivery plus a stable receiver-visible idempotency contract.

The fulfillment registration operation key is created once as `order:{OrderId}:fulfillment:register:v{AggregateVersion}`. It is persisted in the uniquely constrained `OutboxMessages.IdempotencyKey`, retained across leases/retries/restarts, included in the event envelope, and sent as the HTTP `Idempotency-Key` header. A receiver must atomically bind that key to its first result and return the same logical result on replay.

Outbox lease state, attempt count, exponential backoff and dead-letter state govern delivery. A timeout after send is ambiguous and must be retried with the same key; it must never create a new key. Reconciliation compares Order, outbox operation key and receiver tracking code before controlled replay.

## Consequences

- The local duplicate-dispatch risk is controlled and testable.
- A mock can verify stable request identity, but it does not prove that the real fulfillment receiver honors the contract.
- Production closure requires a sandbox/real receiver contract test showing one side effect for repeated concurrent requests with the same key.
