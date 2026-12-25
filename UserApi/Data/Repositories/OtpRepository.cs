using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Interfaces;
using UserApi.Core.Models;
using UserApi.Data;
using UserApi.Helper;

namespace UserApi.Data.Repositories
{
    public class OtpRepository : IOtpRepository
    {
        private readonly ApiDbContext _context;

        public OtpRepository(ApiDbContext context)
        {
            _context = context;
        }

        public async Task SaveOtpAsync(Otp otp)
        {
            await _context.Otps.AddAsync(otp);
            await _context.SaveChangesAsync();
        }

        public async Task<Otp?> GetOtpAsync(string userId, string otp)
        {
            var candidates = await GetActiveOtpsAsync(userId);
            return candidates.FirstOrDefault(o =>
                !string.IsNullOrWhiteSpace(o.Salt) &&
                OtpHasher.Verify(userId, otp, o.Salt, o.Code));
        }

        public async Task<IReadOnlyList<Otp>> GetActiveOtpsAsync(string userId)
        {
            return await _context.Otps
                .Where(o => o.UserId == userId && !o.IsUsed && o.ExpiryTime > DateTime.UtcNow)
                .OrderByDescending(o => o.Id)
                .ToListAsync();
        }

        public async Task<bool> MarkOtpAsUsedAsync(Otp otp)
        {
            return await TryConsumeOtpAsync(otp.Id, int.MaxValue);
        }

        public async Task<bool> TryConsumeOtpAsync(int otpId, int maxAttemptCount)
        {
            var affected = await _context.Otps
                .Where(o => o.Id == otpId && !o.IsUsed && o.ExpiryTime > DateTime.UtcNow && o.AttemptCount < maxAttemptCount)
                .ExecuteUpdateAsync(setters => setters.SetProperty(o => o.IsUsed, true));

            return affected == 1;
        }

        public async Task<int> RecordFailedAttemptAsync(string userId, int maxAttemptCount)
        {
            var latestActiveOtpId = await _context.Otps
                .Where(o => o.UserId == userId && !o.IsUsed && o.ExpiryTime > DateTime.UtcNow && o.AttemptCount < maxAttemptCount)
                .OrderByDescending(o => o.Id)
                .Select(o => o.Id)
                .FirstOrDefaultAsync();

            if (latestActiveOtpId == 0)
                return 0;

            return await _context.Otps
                .Where(o => o.Id == latestActiveOtpId && !o.IsUsed && o.ExpiryTime > DateTime.UtcNow && o.AttemptCount < maxAttemptCount)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(o => o.AttemptCount, o => o.AttemptCount + 1)
                    .SetProperty(o => o.IsUsed, o => o.AttemptCount + 1 >= maxAttemptCount));
        }
    }
}
