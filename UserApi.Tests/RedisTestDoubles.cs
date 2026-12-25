using System.Collections.Concurrent;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using StackExchange.Redis;
using UserApi.Services.Cache;

namespace UserApi.Tests;

internal sealed class MemoryRedisStore(bool throwOnAccess = false) : IRedisStore, IRedisRateLimitStore
{
    private readonly ConcurrentDictionary<string, byte[]> _values = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, long> _counters = new(StringComparer.Ordinal);
    public TimeSpan? LastTtl { get; private set; }

    public Task<byte[]?> GetAsync(string key, CancellationToken ct = default)
    {
        ThrowIfNeeded();
        return Task.FromResult(_values.TryGetValue(key, out var value) ? value : null);
    }

    public Task SetAsync(string key, byte[] value, TimeSpan ttl, CancellationToken ct = default)
    {
        ThrowIfNeeded();
        LastTtl = ttl;
        _values[key] = value;
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken ct = default)
    {
        ThrowIfNeeded();
        _values.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    public Task<long> IncrementWithExpiryAsync(string key, TimeSpan window, CancellationToken ct = default)
    {
        ThrowIfNeeded();
        return Task.FromResult(_counters.AddOrUpdate(key, 1, static (_, value) => value + 1));
    }

    private void ThrowIfNeeded()
    {
        if (throwOnAccess)
            throw new RedisConnectionException(ConnectionFailureType.UnableToResolvePhysicalConnection, "Redis test outage");
    }
}

internal sealed class TestHostEnvironment : IHostEnvironment
{
    public string EnvironmentName { get; set; } = Environments.Production;
    public string ApplicationName { get; set; } = "UserApi.Tests";
    public string ContentRootPath { get; set; } = Directory.GetCurrentDirectory();
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

internal sealed class TestRedisConnectionProvider(bool enabled, bool fallback = true) : IRedisConnectionProvider
{
    public bool Enabled => enabled;
    public bool FallbackEnabled => fallback;
    public bool UsesDedicatedCoordinationConnection => false;
    public Task<IConnectionMultiplexer> GetConnectionAsync() => throw new NotSupportedException();
    public Task<IConnectionMultiplexer> GetCoordinationConnectionAsync() => throw new NotSupportedException();
    public Task<RedisDependencyHealth> CheckHealthAsync(CancellationToken ct = default) =>
        Task.FromResult(new RedisDependencyHealth(enabled, false, fallback, fallback ? "Degraded" : "Unhealthy"));
    public Task<RedisDependencyHealth> CheckCoordinationHealthAsync(CancellationToken ct = default) =>
        Task.FromResult(new RedisDependencyHealth(enabled, false, fallback, fallback ? "Degraded" : "Unhealthy"));
}
