using System.Threading.Tasks;
using UserApi.Core.Models;

namespace UserApi.Core.Interfaces
{
    public interface IOtpRepository
    {
        Task<Otp?> GetOtpAsync(string userId, string otp);
        Task<IReadOnlyList<Otp>> GetActiveOtpsAsync(string userId);
        Task SaveOtpAsync(Otp otp);
        Task<bool> MarkOtpAsUsedAsync(Otp otp);
        Task<bool> TryConsumeOtpAsync(int otpId, int maxAttemptCount);
        Task<int> RecordFailedAttemptAsync(string userId, int maxAttemptCount);
    }
}
