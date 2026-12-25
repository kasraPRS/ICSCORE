using StackExchange.Redis;

namespace UserApi.Services.Cache;

public sealed record RedisDependencyHealth(bool Enabled, bool Available, bool FallbackEnabled, string Status);

public interface IRedisConnectionProvider
{
    bool Enabled { get; }
    bool FallbackEnabled { get; }
    bool UsesDedicatedCoordinationConnection { get; }
    Task<IConnectionMultiplexer> GetConnectionAsync();
    Task<IConnectionMultiplexer> GetCoordinationConnectionAsync();
    Task<RedisDependencyHealth> CheckHealthAsync(CancellationToken ct = default);
    Task<RedisDependencyHealth> CheckCoordinationHealthAsync(CancellationToken ct = default);
}
