# 04 Delivery Schedule

Status: Conditionally Ready.

Tests added before this pass:

- `DeliveryScheduleTests.GetAvailableDatesAsync_CreatesSlotsFromActiveWindows`
- `DeliveryScheduleTests.GetAvailableSlotsForDateAsync_RejectsDateOutsidePlanningWindow`
- `DeliveryScheduleTests.ValidateScheduleAsync_CustomModeSortsSelectedSlots`
- `DeliveryScheduleTests.ValidateScheduleAsync_InvalidModeReturnsStructuredError`

Verified with PostgreSQL integration tests.

Remaining gaps:

- deterministic clock abstraction
- slot full / last capacity concurrency
- blackout and exception date edge cases
- DST/timezone conversion
- order cancellation releasing capacity
- authorization tests for admin delivery endpoints
