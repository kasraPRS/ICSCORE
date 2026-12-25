# 08 Notification

Status: Not Ready.

Current behavior:

- `NotificationService` persists `NotificationRequest`.
- Delivery is simulated with `Console.WriteLine`.
- SignalR hub exists for OTP sending.

Tests added:

- Notification persistence test.

Remaining gaps:

- provider abstraction
- production provider guard
- retry and duplicate prevention
- template/localization behavior
- recipient validation
- audit and correlation id
- secret masking
