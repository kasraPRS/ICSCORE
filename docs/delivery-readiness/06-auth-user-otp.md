# 06 Auth User OTP

Status: Partially Covered / Not Ready overall.

Changes already made:

- `IOtpRepository.GetOtpAsync` nullable contract now matches implementation.
- Registration now rejects duplicate phone numbers before creating a user or wallet.
- OTP verification now returns the wallet loaded from `IWalletRepository`, instead of relying on an unloaded `ApplicationUser.Wallet` navigation property.
- `AuthManagementController.GenerateOtp` no longer returns the OTP in Production responses. Non-production OTP exposure now requires explicit `Auth:ExposeOtpInResponse=true`.
- OTP generation now uses `RandomNumberGenerator.GetInt32` instead of `Random`.
- OTP storage now persists a salted SHA-256 hash plus per-row salt instead of the plaintext OTP.
- OTP consumption now uses a conditional PostgreSQL update so two concurrent verification requests cannot both consume the same OTP.
- OTP verification now records failed attempts against the latest active OTP and locks it after 5 failed attempts.
- Migration `20260717120000_HardenOtpStorage` adds `Otps.Salt` and marks pre-existing plaintext OTP rows as used because they cannot be safely converted to salted hashes.
- Migration `20260717123000_AddOtpAttemptLimit` adds `Otps.AttemptCount`.

Tests added:

- OTP generated code can be verified once.
- Reused OTP is rejected.
- Expired OTP is rejected.
- OTP generated code is not stored as plaintext.
- Concurrent OTP verification consumes the OTP once.
- Valid OTP remains accepted before the attempt limit.
- OTP is locked after maximum failed attempts.
- Duplicate phone registration is rejected without creating a user or wallet.
- Valid OTP verification returns JWT, wallet id, and wallet balance from repository data.
- Invalid OTP verification does not issue a JWT and does not load wallet data.
- `SecurityArchitectureTests.GenerateOtp_InProduction_DoesNotExposeOtpEvenWhenFeatureFlagIsEnabled`
- `SecurityArchitectureTests.GenerateOtp_InDevelopment_ExposesOtpOnlyWhenFeatureFlagIsEnabled`

Remaining gaps:

- registration and login integration tests
- duplicate email controller/integration coverage
- normalization
- invalid password
- inactive/locked users
- JWT issuer/audience/signature/expiry tests
- refresh token and logout flows if product requires them
- OTP resend cooldown, brute force, per-user/per-IP rate limits
- account enumeration prevention
- Resend cooldown, per-IP/per-user rate limiting, and account enumeration controls remain required for delivery readiness.
