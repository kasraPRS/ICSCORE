# 10 Job Scheduler

Status: Not Ready.

Findings:

- `JobController` now requires `Admin` authorization for `schedule-job`.
- Hangfire dashboard now uses an authorization filter requiring an authenticated `Admin`.
- `JobScheduler` uses `DateTime.Now` to compute delays.
- Job controller processing now uses `ILogger`; `JobScheduler` still uses direct time arithmetic and needs lifecycle tests.

Tests added:

- `SecurityArchitectureTests.SensitiveControllers_RequireExpectedRoles`

Required next work:

- request validation and behavior tests
- idempotency and duplicate scheduling
- delayed/immediate/recurring job behavior
- job payload serialization
- failure/retry/cancellation behavior
- audit trail
