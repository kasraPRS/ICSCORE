namespace UserApi.Services.Cache;

public interface IRedisStore
{
    Task<byte[]?> GetAsync(string key, CancellationToken ct = default);
    Task SetAsync(string key, byte[] value, TimeSpan ttl, CancellationToken ct = default);
    Task RemoveAsync(string key, CancellationToken ct = default);
}

public interface IRedisRateLimitStore
{
    Task<long> IncrementWithExpiryAsync(string key, TimeSpan window, CancellationToken ct = default);
}
