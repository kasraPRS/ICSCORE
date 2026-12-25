using Microsoft.Extensions.Options;

namespace UserApi.Services.Cache;

public interface ICacheTtlPolicy
{
    TimeSpan ApplyJitter(TimeSpan ttl);
}

public sealed class CacheTtlPolicy(IOptions<CacheOptions> options) : ICacheTtlPolicy
{
    private readonly int _jitterPercent = Math.Clamp(options.Value.TtlJitterPercent, 0, 50);

    public TimeSpan ApplyJitter(TimeSpan ttl)
    {
        if (ttl <= TimeSpan.Zero || _jitterPercent == 0)
            return ttl;

        var range = ttl.TotalMilliseconds * _jitterPercent / 100d;
        var offset = (Random.Shared.NextDouble() * 2d - 1d) * range;
        return TimeSpan.FromMilliseconds(Math.Max(1, ttl.TotalMilliseconds + offset));
    }
}
