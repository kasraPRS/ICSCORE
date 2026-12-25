namespace UserApi.Services.Security;

public sealed record RateLimitDecision(bool Allowed, int Limit, long Count, TimeSpan Window, bool UsedRedis);

public interface IDistributedRateLimiter
{
    Task<RateLimitDecision> CheckAsync(
        string purpose,
        string subject,
        int limit,
        TimeSpan window,
        CancellationToken ct = default);
}
