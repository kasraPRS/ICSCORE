using StackExchange.Redis;

namespace UserApi.Services.Cache;

public sealed class RedisStore(IRedisConnectionProvider connections) : IRedisStore
{
    public async Task<byte[]?> GetAsync(string key, CancellationToken ct = default)
    {
        var database = await GetDatabaseAsync(ct);
        var value = await database.StringGetAsync(key).WaitAsync(ct);
        return value.IsNull ? null : (byte[]?)value;
    }

    public async Task SetAsync(string key, byte[] value, TimeSpan ttl, CancellationToken ct = default)
    {
        var database = await GetDatabaseAsync(ct);
        await database.StringSetAsync(key, value, ttl).WaitAsync(ct);
    }

    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        var database = await GetDatabaseAsync(ct);
        await database.KeyDeleteAsync(key).WaitAsync(ct);
    }

    private async Task<IDatabase> GetDatabaseAsync(CancellationToken ct)
    {
        var connection = await connections.GetConnectionAsync().WaitAsync(ct);
        return connection.GetDatabase();
    }
}
