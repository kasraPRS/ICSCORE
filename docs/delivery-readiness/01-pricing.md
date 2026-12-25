# 01 Pricing

## Status

Conditionally Ready.

## Root Cause Fixed

Two Pricing tests failed with `No active price was found for product ...` because the test fixture seeded `ProductPrice.ValidFrom` and `PricingRuleSet.EffectiveFromUtc` from `DateTime.UtcNow`, while two tests ran the engine with a fake clock fixed at 2026-07-16. From the fake clock's perspective, the seeded price was in the future and therefore inactive.

Classification:

- Test fixture: yes
- Seed data: yes
- ActiveFrom/ActiveTo: yes
- UTC/local time: not a local-time bug; it was inconsistent clock source usage
- Missing price/product activation/query filter/transaction handling: not the root cause

## Changes

- `PricingEngineTests.SeedProductWithPricesAsync` now accepts `effectiveAtUtc`.
- Time-bound Pricing tests seed prices and rule sets relative to the fake clock used by the engine.

## Tests

- `dotnet test UserApi.sln --no-build --filter FullyQualifiedName~PricingEngineTests`: passed, 6 passed.
- Full solution regression after additional work: passed.

## Remaining Gaps

Pricing has good coverage for active price selection, priority, quote snapshot, expiry boundary, payment snapshot, and order consistency. Still pending for full delivery-readiness:

- product inactive explicit test
- missing active price explicit test
- invalid/zero/negative quantity matrix
- overflow and decimal precision stress tests
- concurrent quote creation
- rollback/audit discrepancy tests
- coupon/offer/tax rule expansion when operational models exist

## Delivery Status

Conditionally Ready.
