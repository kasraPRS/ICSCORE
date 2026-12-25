using System.Security.Cryptography;
using UserApi.Core.Interfaces;
using UserApi.Core.Models;
using UserApi.Helper;

namespace UserApi.Services
{
    public class OtpService : IOtpService
    {
        private const int MaxAttemptCount = 5;
        private readonly IOtpRepository _otpRepository;

        public OtpService(IOtpRepository otpRepository)
        {
            _otpRepository = otpRepository;
        }

        public async Task<string> GenerateOtpAsync(string phoneNumber, string userId)
        {
            var code = RandomNumberGenerator.GetInt32(100000, 1_000_000).ToString();
            var salt = OtpHasher.CreateSalt();
            var otp = new Otp
            {
                UserId = userId,
                PhoneNumber = phoneNumber,
                Code = OtpHasher.Hash(userId, code, salt),
                Salt = salt,
                ExpiryTime = DateTime.UtcNow.AddMinutes(5),
                AttemptCount = 0,
                IsUsed = false
            };

            await _otpRepository.SaveOtpAsync(otp);
            return code;
        }

        public async Task<bool> VerifyOtpAsync(string userId, string otp)
        {
            var result = await VerifyOtpDetailedAsync(userId, otp);
            return result.IsValid;
        }

        public async Task<OtpVerifyResult> VerifyOtpDetailedAsync(string userId, string otp)
        {
            if (string.IsNullOrWhiteSpace(otp))
            {
                await _otpRepository.RecordFailedAttemptAsync(userId, MaxAttemptCount);
                return new OtpVerifyResult { IsValid = false, ErrorCode = "INVALID_OTP" };
            }

            var activeOtps = await _otpRepository.GetActiveOtpsAsync(userId);
            var storedOtp = activeOtps.FirstOrDefault(candidate =>
                candidate.AttemptCount < MaxAttemptCount &&
                !string.IsNullOrWhiteSpace(candidate.Salt) &&
                OtpHasher.Verify(userId, otp, candidate.Salt, candidate.Code));

            if (storedOtp == null)
            {
                await _otpRepository.RecordFailedAttemptAsync(userId, MaxAttemptCount);
                return new OtpVerifyResult { IsValid = false, ErrorCode = "INVALID_OTP" };
            }

            if (storedOtp.ExpiryTime <= DateTime.UtcNow)
            {
                return new OtpVerifyResult { IsValid = false, ErrorCode = "OTP_EXPIRED" };
            }

            var consumed = await _otpRepository.TryConsumeOtpAsync(storedOtp.Id, MaxAttemptCount);
            return consumed
                ? new OtpVerifyResult { IsValid = true }
                : new OtpVerifyResult { IsValid = false, ErrorCode = "INVALID_OTP" };
        }
    }
}
