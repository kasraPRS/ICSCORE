using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using StackExchange.Redis;
using UserApi.Services.Cache;
using UserApi.Services.Observability;
using UserApi.Services.Security;

namespace UserApi.Tests;

public sealed class RedisIntegrationTests
{
    [Fact]
    [Trait("Category", "RedisIntegration")]
    public async Task RealRedis_RoundTripInvalidationHealthAndSharedRateLimit()
    {
        var connectionString = RequiredRedisConnectionString();
        var coordinationConnectionString = RequiredCoordinationConnectionString();

        var options = Options.Create(new CacheOptions
        {
            Enabled = true,
            ConnectionString = connectionString,
            CoordinationConnectionString = coordinationConnectionString,
            TlsCaCertificatePath = Environment.GetEnvironmentVariable("REDIS_TEST_CA_CERTIFICATE") ?? string.Empty,
            KeyPrefix = "icscore-test",
            FailureFallbackEnabled = true,
            ConnectTimeoutMs = 500,
            SyncTimeoutMs = 500,
            AsyncTimeoutMs = 500,
            MaxFailureDelayMs = 750,
            HealthTimeoutMs = 750,
            TtlJitterPercent = 0,
            DistributedRateLimitingEnabled = true
        });
        await using var providerOne = new RedisConnectionProvider(options, NullLogger<RedisConnectionProvider>.Instance);
        await using var providerTwo = new RedisConnectionProvider(options, NullLogger<RedisConnectionProvider>.Instance);
        var storeOne = new RedisStore(providerOne);
        var rateStoreOne = new RedisRateLimitStore(providerOne);
        var rateStoreTwo = new RedisRateLimitStore(providerTwo);
        var keys = new RedisKeyFactory(new TestHostEnvironment(), options);
        var telemetry = new RedisTelemetry();
        var cache = new RedisCacheService(
            storeOne,
            keys,
            new RedisCacheSerializer(),
            new CacheTtlPolicy(options),
            telemetry,
            options,
            NullLogger<RedisCacheService>.Instance);
        var logicalKey = $"integration:round-trip:run:{Guid.NewGuid():N}:v1";

        await cache.SetAsync(logicalKey, new CacheSample("real-redis", 42), TimeSpan.FromMinutes(1));
        var connectionOne = await providerOne.GetConnectionAsync();
        var connectionTwo = await providerTwo.GetConnectionAsync();
        var coordinationConnection = await providerOne.GetCoordinationConnectionAsync();
        var coordinationConnectionTwo = await providerTwo.GetCoordinationConnectionAsync();
        var remainingTtl = await connectionOne.GetDatabase().KeyTimeToLiveAsync(keys.Qualify(logicalKey));
        var stored = await cache.GetAsync<CacheSample>(logicalKey);
        await cache.RemoveAsync(logicalKey);
        var removed = await cache.GetAsync<CacheSample>(logicalKey);
        var health = await providerOne.CheckHealthAsync();

        Assert.NotSame(connectionOne, connectionTwo);
        if (!string.Equals(connectionString, coordinationConnectionString, StringComparison.Ordinal))
        {
            Assert.NotSame(connectionOne, coordinationConnection);
            Assert.NotSame(connectionTwo, coordinationConnectionTwo);
        }
        Assert.NotNull(remainingTtl);
        Assert.InRange(remainingTtl!.Value, TimeSpan.FromSeconds(50), TimeSpan.FromMinutes(1));
        Assert.Equal(new CacheSample("real-redis", 42), stored);
        Assert.Null(removed);
        Assert.True(health.Available);

        var limiterOne = CreateLimiter(rateStoreOne, keys, providerOne, telemetry, options);
        var limiterTwo = CreateLimiter(rateStoreTwo, keys, providerTwo, telemetry, options);
        var subject = Guid.NewGuid().ToString("N");
        var decisions = new[]
        {
            await limiterOne.CheckAsync("integration", subject, 2, TimeSpan.FromMinutes(1)),
            await limiterTwo.CheckAsync("integration", subject, 2, TimeSpan.FromMinutes(1)),
            await limiterOne.CheckAsync("integration", subject, 2, TimeSpan.FromMinutes(1))
        };

        Assert.Equal(2, decisions.Count(decision => decision.Allowed));
        Assert.Single(decisions, decision => !decision.Allowed);
        Assert.All(decisions, decision => Assert.True(decision.UsedRedis));
    }

    [Fact]
    [Trait("Category", "RedisIntegration")]
    public async Task UnreachableRedis_FallsBackWithinConfiguredDeadline()
    {
        var options = Options.Create(new CacheOptions
        {
            Enabled = true,
            ConnectionString = "127.0.0.1:1",
            FailureFallbackEnabled = true,
            AbortOnConnectFail = false,
            ConnectTimeoutMs = 100,
            SyncTimeoutMs = 100,
            AsyncTimeoutMs = 100,
            MaxFailureDelayMs = 250,
            FailureCircuitBreakSeconds = 1,
            TtlJitterPercent = 0
        });
        await using var provider = new RedisConnectionProvider(options, NullLogger<RedisConnectionProvider>.Instance);
        var telemetry = new RedisTelemetry();
        var cache = new RedisCacheService(
            new RedisStore(provider),
            new RedisKeyFactory(new TestHostEnvironment(), options),
            new RedisCacheSerializer(),
            new CacheTtlPolicy(options),
            telemetry,
            options,
            NullLogger<RedisCacheService>.Instance);
        var started = System.Diagnostics.Stopwatch.StartNew();

        var result = await cache.GetOrSetAsync(
            "integration:outage:public:test:v1",
            _ => Task.FromResult<string?>("postgresql-fallback"));
        await cache.SetAsync("integration:outage:public:write:v1", "ignored");
        await cache.RemoveAsync("integration:outage:public:remove:v1");
        var snapshot = telemetry.Snapshot();

        Assert.Equal("postgresql-fallback", result);
        Assert.True(started.Elapsed < TimeSpan.FromSeconds(2), $"Fallback took {started.Elapsed}.");
        Assert.True(snapshot.Failures >= 1);
        Assert.True(snapshot.Fallbacks >= 3);
    }

    [Fact]
    [Trait("Category", "RedisIntegration")]
    public async Task SignalR_TwoApiHostsDeliverAcrossRedisBackplane()
    {
        var connectionString = RequiredCoordinationConnectionString();
        await using var apiOne = await StartSignalRHostAsync(connectionString);
        await using var apiTwo = await StartSignalRHostAsync(connectionString);
        var received = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var client = new HubConnectionBuilder()
            .WithUrl($"{GetAddress(apiOne)}/integration-hub")
            .WithAutomaticReconnect()
            .Build();
        client.On<string>("integration-message", message => received.TrySetResult(message));

        await client.StartAsync();
        var expected = $"cross-instance-{Guid.NewGuid():N}";
        await apiTwo.Services.GetRequiredService<IHubContext<IntegrationHub>>()
            .Clients.All.SendAsync("integration-message", expected);

        Assert.Equal(expected, await received.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        await client.StopAsync();
    }

    private static RedisRateLimiter CreateLimiter(
        IRedisRateLimitStore store,
        IRedisKeyFactory keys,
        IRedisConnectionProvider provider,
        RedisTelemetry telemetry,
        IOptions<CacheOptions> options) =>
        new(store, keys, provider, telemetry, options, NullLogger<RedisRateLimiter>.Instance);

    private static string RequiredRedisConnectionString()
    {
        var connectionString = Environment.GetEnvironmentVariable("REDIS_TEST_CONNECTION");
        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            "REDIS_TEST_CONNECTION is required. Redis integration tests must execute and may not be skipped.");
        return connectionString!;
    }

    private static string RequiredCoordinationConnectionString()
    {
        var connectionString = Environment.GetEnvironmentVariable("REDIS_COORDINATION_TEST_CONNECTION");
        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            "REDIS_COORDINATION_TEST_CONNECTION is required. Coordination integration tests must execute and may not be skipped.");
        return connectionString!;
    }

    private static async Task<WebApplication> StartSignalRHostAsync(string connectionString)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        var redisOptions = new CacheOptions
        {
            TlsCaCertificatePath = Environment.GetEnvironmentVariable("REDIS_TEST_CA_CERTIFICATE") ?? string.Empty
        };
        builder.Services.AddSignalR().AddStackExchangeRedis(options =>
        {
            options.Configuration = RedisConfigurationFactory.Create(connectionString, redisOptions);
            options.Configuration.ChannelPrefix = RedisChannel.Literal(
                "icscore-test:production:signalr:integration");
        });
        var app = builder.Build();
        app.MapHub<IntegrationHub>("/integration-hub");
        await app.StartAsync();
        return app;
    }

    private static string GetAddress(WebApplication app) =>
        app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single();

    private sealed record CacheSample(string Name, int Count);
    private sealed class IntegrationHub : Hub;
}
