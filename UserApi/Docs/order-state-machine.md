# Order State Machine

## Goal

Order lifecycle changes are centralized in `IOrderStateMachine` / `OrderStateMachine`. Production code must not assign `CustomerOrder.Status` or `CustomerOrder.PaymentStatus` directly outside this service. A source-scan architecture test enforces this rule for production paths.

## Current Legacy Model

Before this change, `CustomerOrder` had:

- `CustomerOrderId` primary key.
- `Status` as persisted `CustomerOrderStatus` enum.
- `PaymentStatus` as string, default `Pending`.
- `PaymentTransactionId`, `PaidAt`.
- Fulfillment fields: `FulfillmentTrackingCode`, `FulfillmentState`, `FulfillmentStatePersian`, courier fields, `SentToFulfillmentAt`, `LastFulfillmentSyncAt`, `FulfillmentLastMessage`.
- Inventory state in separate `InventoryReservation` aggregate.
- No order state version, no order history table, no refund table, no official manual review or expiration fields.

## Official Statuses

| Status | Meaning | Terminal |
|---|---|---:|
| `Draft` | Order is not submitted yet. Legacy-compatible. | No |
| `Submitted` | Order exists and is pending payment or dispatch. | No |
| `SentToFulfillment` | Fulfillment has accepted/registered the order. | No |
| `Processing` | ICSCORE has registered the paid order for processing. Previously tracked orders can also enter this state through Fulfillment. | No |
| `Delivering` | Fulfillment/courier is delivering. | No |
| `Delivered` | Completed delivery. | Yes |
| `ManualReview` | Automation is paused until admin decision. | No |
| `Failed` | Fulfillment or lifecycle failure that may be retried/reviewed. | No |
| `Expired` | Unpaid order expired. | Yes |
| `Cancelled` | Order cancelled. | Yes |

`PaymentStatus` remains string-compatible (`Pending`, `Paid`, `Failed`). Inventory status remains in `InventoryReservationStatus`.

## Transition Matrix

| From | Trigger | To | Actors | Reason |
|---|---|---|---|---|
| `Draft` | `CustomerCheckout` | `Submitted` | Customer, InternalSystem | No |
| `Submitted` | `PaymentStarted` | `Submitted` | Customer, PaymentSystem | No |
| `Submitted` | `PaymentVerified`, `PaymentCallback` | `Submitted` | PaymentSystem, InternalSystem | No |
| `Submitted` | `PaymentFailed` | `Cancelled` | PaymentSystem | Yes |
| `Submitted` | `InternalOrderRegistered` | `Processing` | InternalSystem | No |
| `Submitted` | `FulfillmentAccepted` | `SentToFulfillment` | FulfillmentSystem, InternalSystem | No |
| `SentToFulfillment` | `FulfillmentProcessing` | `Processing` | FulfillmentSystem, InternalSystem | No |
| `Processing` | `FulfillmentProcessing` | `Delivering` | FulfillmentSystem | No |
| `SentToFulfillment`, `Processing`, `Delivering` | `FulfillmentCompleted` | `Delivered` | FulfillmentSystem | No |
| `SentToFulfillment`, `Processing`, `Delivering` | `FulfillmentFailed` | `Failed` | FulfillmentSystem | Yes |
| `Failed` | `FulfillmentRetry` | `SentToFulfillment` | Admin | Yes |
| `Draft`, `Submitted` | `CustomerCancellation` | `Cancelled` | Customer | Yes |
| `Draft`, `Submitted` | `AdminCancellation` | `Cancelled` | Admin | Yes |
| `Draft`, `Submitted` | `OrderExpired` | `Expired` | BackgroundJob | Yes |
| `Submitted`, `SentToFulfillment`, `Processing`, `Failed` | `ManualReviewRequested` | `ManualReview` | Admin, InternalSystem | Yes |
| `ManualReview` | `ManualReviewApproved` | `Submitted` | Admin | Yes |
| `ManualReview` | `ManualReviewRejected` | `Cancelled` | Admin | Yes |

Administrative override is supported only through the state machine, only for Admin, with mandatory reason and history flag `IsAdministrativeOverride`.

## Guards

- Payment verification requires amount equal to `CustomerOrder.TotalAmount` and a non-empty external reference.
- Internal registration requires a paid order with captured inventory.
- Paid orders cannot be directly cancelled through normal cancellation; they require manual review/refund workflow.
- Completed/cancelled/expired orders have no normal outgoing transitions.
- Expiration applies only to unpaid non-terminal orders.
- Fulfillment completion requires paid order.
- Fulfillment retry is capped at 3 attempts.
- Sensitive transitions require reason.

## State Version And Idempotency

`CustomerOrder.StateVersion` increments once per successful transition. `ExpectedStateVersion` rejects stale writes with `ORDER_STATE_VERSION_CONFLICT`.

`OrderStatusHistory` has unique `(OrderId, IdempotencyKey)` when a key is supplied. Repeating the same key returns the previous result without incrementing version. Reusing a key with conflicting trigger/actor/reference returns `ORDER_IDEMPOTENCY_CONFLICT`.

## History

`OrderStatusHistories` is append-only by convention and contains from/to status, trigger, actor, actor user id, reason, version, override flag, idempotency key, correlation id, external reference, payment/fulfillment before/after values, metadata JSON, IP, failure code, and timestamp.

## Side Effects

- `PaymentVerified` / `PaymentCallback`: marks payment paid and calls `InventoryReservationService.CaptureForPaidOrderAsync` in the same database transaction.
- `CustomerCancellation`, `AdminCancellation`, `PaymentFailed`, `OrderExpired`: releases active inventory reservation.
- The customer wallet payment API records internal registration in the same database transaction as payment verification and inventory capture.
- Pending registration events from older versions use the local transition. Orders with a stored Fulfillment tracking code still use the legacy status sync.

## Expiration

`OrderExpirationJob.ExpirePendingOrdersAsync` queries by `ExpiresAtUtc`, skips paid/completed/cancelled/expired orders, batches with `Take`, and calls the state machine with idempotency key `order:{id}:expire`.

## Cancellation And Refund

Unpaid `Draft`/`Submitted` orders can be cancelled by owner or admin with reason. Paid orders are not blindly cancelled. Refunds are modeled in `OrderRefunds`; this implementation creates `Requested` refunds only and does not fake completed refunds. Total open/completed refund amount cannot exceed paid order amount.

## Fulfillment Failure

Fulfillment callbacks map known states to transitions. Unknown states update fulfillment fields only. Failed fulfillment records failure code/reason and can be retried by Admin up to the configured in-code limit.

## APIs

Admin:

- `GET /api/admin/orders/{id}/state`
- `GET /api/admin/orders/{id}/allowed-transitions`
- `GET /api/admin/orders/{id}/status-history`
- `POST /api/admin/orders/{id}/transition`
- `POST /api/admin/orders/{id}/cancel`
- `POST /api/admin/orders/{id}/manual-review`
- `POST /api/admin/orders/{id}/manual-review/approve`
- `POST /api/admin/orders/{id}/manual-review/reject`
- `POST /api/admin/orders/{id}/fulfillment/retry`
- `POST /api/admin/orders/{id}/refunds`
- `GET /api/admin/orders/{id}/refunds`

Customer:

- `POST /api/orders/{id}/cancel`

Existing order list/get/create/pay endpoints remain compatible.

## Error Codes

Important codes: `ORDER_NOT_FOUND`, `ORDER_TRANSITION_NOT_ALLOWED`, `ORDER_STATE_VERSION_CONFLICT`, `ORDER_REASON_REQUIRED`, `ORDER_PAYMENT_NOT_CONFIRMED`, `ORDER_ALREADY_CANCELLED`, `ORDER_ALREADY_EXPIRED`, `ORDER_NOT_CANCELLABLE`, `ORDER_REFUND_AMOUNT_INVALID`, `ORDER_REFUND_EXCEEDS_PAID_AMOUNT`, `ORDER_FULFILLMENT_RETRY_NOT_ALLOWED`, `ORDER_MANUAL_REVIEW_REQUIRED`, `ORDER_IDEMPOTENCY_CONFLICT`, `ORDER_ACTOR_NOT_ALLOWED`.

## Migration

Migration `20260716090000_AddOrderStateMachine` adds lifecycle columns to `CustomerOrders`, creates `OrderStatusHistories`, creates `OrderRefunds`, and adds indexes for status, expiration, payment reference, history ordering, idempotency, and refund status.

Legacy enum values are preserved. New values are additive: `ManualReview = 80`, `Expired = 98`.

## Testing

Run:

```bash
dotnet build UserApi/UserApi.csproj
dotnet test UserApi.Tests/UserApi.Tests.csproj --no-restore --logger "console;verbosity=normal"
dotnet test UserApi.Tests/UserApi.Tests.csproj --filter "OrderState" --logger "console;verbosity=detailed"
```

Order tests cover matrix consistency, invalid transitions, actors/reasons, version conflict, history, idempotency, expiration, refund limits, and direct-assignment architecture guard.

## Known Limits

- Refund provider integration is not implemented; refunds are `Requested`, not `Completed`.
- Fine-grained permission policies are represented by Admin role endpoints in the current authorization model.
- Full external payment gateway callbacks are not present in the current backend; wallet payment uses the same state-machine transition with an internal actor.
