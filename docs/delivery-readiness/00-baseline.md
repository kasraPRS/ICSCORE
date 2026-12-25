# 00 Baseline

Date: 2026-07-17

## Repository State

- Branch: `product-modules-delivery-assessment`
- Solution: `UserApi.sln`
- Test project: `UserApi.Tests`
- Test database: local PostgreSQL or `ICSCORE_TEST_POSTGRES`
- Docker/Testcontainers: not added

## Current Verification

- `dotnet restore UserApi.sln`: passed.
- `dotnet build UserApi.sln --no-restore`: passed.
- Build warnings observed on full rebuild after this pass: 91 warnings, mostly existing nullable warnings, migration type-name warnings, obsolete Hangfire PostgreSQL overload, and H3 API obsolescence.
- `dotnet test UserApi.sln --no-build`: passed three consecutive times after OTP attempt-limit and payment-race hardening, 125 passed, 0 failed, 0 skipped.

## Existing Uncommitted Work Preserved

- Pricing fixture clock alignment.
- Card repository/service hardening.
- OTP repository nullable contract fix.
- OTP salted-hash storage and atomic one-time consumption.
- OTP failed-attempt limit with PostgreSQL-backed lockout.
- Order payment concurrent retry now rechecks already-paid state before returning insufficient balance.
- Tests for Card, Cache, Notification, Delivery Schedule, OTP.
- Fulfillment HTTP client contract tests for token caching, authorization, numeric status parsing, HTTP errors, and missing token responses.
- Auth/User tests for duplicate phone rejection and OTP verification wallet response.
- CardDetail tests for normalization, masking, CVV2 non-persistence, duplicate normalized cards, and ownership rejection.
- Catalog lookup tests for Brand/Unit/Supplier duplicate validation and not-found behavior.
- Basket controller tests for publish invariants, public empty-basket visibility, last-item removal guard, and empty draft admin pricing behavior.
- Financial payment test for concurrent wallet debit idempotency and single fulfillment outbox request.
- Initial audit note in `UserApi/Docs/testing-coverage-audit.md`.

## Source Inventory Summary

- Controller files: 35
- Service files: 37
- Repository files: 12
- Static HTTP attribute scan: approximately 180 attributes, including commented code in `TransactionController`.
- SignalR hub: `NotificationHub`.
- Hangfire job flows: fulfillment sync, outbox dispatch/cleanup, inventory reservation expiration, order expiration, and legacy `schedule-job`.
- External dependencies: PostgreSQL/PostGIS, Redis, Hangfire, Fulfillment HTTP API, ASP.NET Identity/JWT, SignalR.

## Known Code Findings

- `CategoryController` returned raw `Category` entities for create/update, which could expose recursive navigation graphs. This has been fixed in the Category phase.
- `TransactionController` is commented out and should be treated as inactive until a product decision is made.
- `MockFulfillmentController` is present for local/sandbox behavior and now returns `404` in Production.
- Direct `DateTime.UtcNow` usage is widespread. The Pricing test failure was already fixed by aligning fixture seed time with the engine clock; Delivery Schedule remains time-dependent and is documented as a future hardening target.
- `DateTime.Now` remains in `JobScheduler` and `WeatherForecastController`.
- `Console.WriteLine` remains in notification, fulfillment sync, tests, and service registration paths. Job controller exception and process logs now use structured `ILogger`.
- Redis health uses `ConnectionMultiplexer` directly in the controller.
- `HttpContext` is used directly in several controllers/handlers for trace/user/IP context.

## Proposal Document

The baseline review used the external Persian software project assessment and commercial proposal.

Relevant high-level commitments inferred from the document:

- Continue without full rewrite.
- Stabilize current backend investment.
- Complete catalog, basket, order, payment/wallet, delivery, service-area, admin, reporting, security, deployment, and support capabilities.
- Use staged delivery with quality reports and acceptance criteria.

## Baseline Status

Conditionally Ready for targeted hardening. Not Ready for final delivery across all requested domains.
