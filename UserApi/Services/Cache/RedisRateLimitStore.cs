using System.Globalization;
using StackExchange.Redis;

namespace UserApi.Services.Cache;

public sealed class RedisRateLimitStore(IRedisConnectionProvider connections) : IRedisRateLimitStore
{
    private const string IncrementScript =
        "local value = redis.call('INCR', KEYS[1]); if value == 1 then redis.call('PEXPIRE', KEYS[1], ARGV[1]); end; return value";

    public async Task<long> IncrementWithExpiryAsync(
        string key,
        TimeSpan window,
        CancellationToken ct = default)
    {
        var connection = await connections.GetCoordinationConnectionAsync().WaitAsync(ct);
        var result = await connection.GetDatabase().ScriptEvaluateAsync(
            IncrementScript,
            [new RedisKey(key)],
            [new RedisValue(Math.Max(1, (long)window.TotalMilliseconds).ToString(CultureInfo.InvariantCulture))])
            .WaitAsync(ct);
        return (long)result;
    }
}
