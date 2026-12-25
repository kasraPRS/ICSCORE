# 11 Security Review

Status: Incomplete, with several high-risk exposure findings closed in this pass.

Findings:

| Severity | Finding | Evidence |
| --- | --- | --- |
| Closed High | Development mock fulfillment endpoint must not be usable in Production | `MockFulfillmentController` now returns `404` in Production; `SecurityArchitectureTests.MockFulfillment_InProduction_ReturnsNotFound` |
| Closed High | Job scheduling endpoint needs explicit authorization | `JobController` now has `[Authorize(Roles = "Admin")]`; `SecurityArchitectureTests.SensitiveControllers_RequireExpectedRoles` |
| Closed High | Hangfire Dashboard exposed without authorization filter | `Startup` now registers `HangfireDashboardAuthorizationFilter` requiring authenticated `Admin` |
| Closed High | Admin fulfillment sync endpoint lacked explicit authorization | `AdminFulfillmentController` now has `[Authorize(Roles = "Admin,Operator")]`; `SecurityArchitectureTests.SensitiveControllers_RequireExpectedRoles` |
| Closed High | OTP secret returned by production generate endpoint | Production response omits `Otp`; non-production exposure requires `Auth:ExposeOtpInResponse=true`; `SecurityArchitectureTests.GenerateOtp_InProduction_DoesNotExposeOtpEvenWhenFeatureFlagIsEnabled` |
| Closed Medium | OTP was stored as plaintext code | `OtpService` now stores salted hashes, `HardenOtpStorage` invalidates existing plaintext rows, and `OtpServiceTests.GenerateOtpAsync_StoresSaltedHashInsteadOfPlaintextOtp` verifies storage |
| Closed Medium | OTP verification had no failed-attempt lockout | `OtpService` records failed attempts and locks after 5 failures; `OtpServiceTests.VerifyOtpAsync_LocksOtpAfterMaximumFailedAttempts` |
| Medium | Transaction API is commented out and undefined | `TransactionController` |
| Medium | Some public catalog/customer order endpoints lack method-level authorization | Requires route-by-route product decision |
| Medium | Console logging remains in notification/fulfillment/service-registration paths | Static scan |
| Medium | OTP resend cooldown and per-IP/per-user rate limiting are still missing | Auth/OTP service and controller |
| Low | Many nullable warnings remain | Build output |

This file is a starting point, not a completed security sign-off.
