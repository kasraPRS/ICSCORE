using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.SignalR;
using UserApi.Helper;
using UserApi.Services.Cache;
using UserApi.Services.Observability;
using UserApi.Services.Security;

namespace UserApi.Tests;

public sealed class RedisArchitectureTests
{
    [Fact]
    public async Task Startup_RedisEnabled_RegistersCacheRateLimiterAndSignalRBackplane()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Redis:Enabled"] = "true",
                ["Redis:ConnectionString"] = "127.0.0.1:1,abortConnect=false",
                ["Redis:SignalRBackplaneEnabled"] = "true",
                ["JwtConfig:Secret"] = "test-only-jwt-secret-at-least-32-bytes",
                ["ConnectionStrings:DevConnection"] = "Host=127.0.0.1;Database=test;Username=test",
                ["ConnectionStrings:HangfireConnection"] = "Host=127.0.0.1;Database=test;Username=test",
                ["Fulfillment:BaseUrl"] = "http://127.0.0.1",
                ["CardSecurity:FingerprintKey"] = "test-only-fingerprint-key-32-bytes"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<Microsoft.Extensions.Hosting.IHostEnvironment>(new TestHostEnvironment());
        new Startup(configuration).ConfigureServices(services);
        await using var provider = services.BuildServiceProvider();

        Assert.IsType<RedisCacheService>(provider.GetRequiredService<ICacheService>());
        Assert.IsType<RedisRateLimiter>(provider.GetRequiredService<IDistributedRateLimiter>());
        Assert.Same(
            provider.GetRequiredService<IRedisConnectionProvider>(),
            provider.GetRequiredService<IRedisConnectionProvider>());
        Assert.IsType<RedisRateLimitStore>(provider.GetRequiredService<IRedisRateLimitStore>());
        Assert.Contains(
            "RedisHubLifetimeManager",
            provider.GetRequiredService<HubLifetimeManager<NotificationHub>>().GetType().Name);
    }

    [Fact]
    public void KeyFactory_UsesEnvironmentVersionAndOpaqueSensitiveScope()
    {
        var options = Options.Create(new CacheOptions { KeyPrefix = "ICSCORE" });
        var keys = new RedisKeyFactory(new TestHostEnvironment(), options);
        var phone = "09120000000";
        var subjectHash = keys.HashScope("otp", phone);
        var key = keys.Create("Identity", "Rate Limit", "OTP", subjectHash);

        Assert.StartsWith("icscore:production:identity:rate-limit:otp:", key);
        Assert.EndsWith(":v1", key);
        Assert.DoesNotContain(phone, key);
    }

    [Fact]
    public void TtlPolicy_AppliesConfiguredBoundedJitter()
    {
        var policy = new CacheTtlPolicy(Options.Create(new CacheOptions { TtlJitterPercent = 10 }));
        var values = Enumerable.Range(0, 100).Select(_ => policy.ApplyJitter(TimeSpan.FromSeconds(100))).ToArray();

        Assert.All(values, ttl => Assert.InRange(ttl.TotalSeconds, 90, 110));
        Assert.True(values.Select(x => x.TotalMilliseconds).Distinct().Count() > 1);
    }

    [Fact]
    public void Serializer_RoundTripsWithoutRuntimeTypeMetadata()
    {
        var serializer = new RedisCacheSerializer();
        var payload = serializer.Serialize(new CacheSample("icscore", 42));
        var json = System.Text.Encoding.UTF8.GetString(payload);

        Assert.DoesNotContain("$type", json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(new CacheSample("icscore", 42), serializer.Deserialize<CacheSample>(payload));
    }

    [Fact]
    public async Task GetOrSet_CollapsesConcurrentMissesWithinAnInstance()
    {
        var cache = CreateCache(new MemoryRedisStore());
        var factoryCalls = 0;
        var requests = Enumerable.Range(0, 50).Select(_ => cache.GetOrSetAsync(
            "catalog:test:public:one:v1",
            async token =>
            {
                Interlocked.Increment(ref factoryCalls);
                await Task.Delay(25, token);
                return "value";
            }));

        var results = await Task.WhenAll(requests);

        Assert.All(results, value => Assert.Equal("value", value));
        Assert.Equal(1, factoryCalls);
    }

    [Fact]
    public async Task RedisOutage_UsesFactoryFallbackWithoutFailingRequest()
    {
        var cache = CreateCache(new MemoryRedisStore(throwOnAccess: true));

        var value = await cache.GetOrSetAsync("catalog:test:public:outage:v1", _ => Task.FromResult<string?>("postgresql"));

        Assert.Equal("postgresql", value);
    }

    [Fact]
    public async Task ServiceAreaInvalidation_RotatesSharedVersion()
    {
        var cache = CreateCache(new MemoryRedisStore());
        var invalidation = new CacheInvalidationService(cache, null!);

        var before = await invalidation.GetVersionAsync(CacheKeys.ServiceAreaLookupVersion);
        await invalidation.InvalidateServiceAreasAsync();
        var after = await invalidation.GetVersionAsync(CacheKeys.ServiceAreaLookupVersion);

        Assert.NotEqual(before, after);
    }

    [Fact]
    public async Task RateLimiter_TwoInstancesShareDistributedCounter()
    {
        var store = new MemoryRedisStore();
        var first = CreateLimiter(store);
        var second = CreateLimiter(store);

        var decisions = await Task.WhenAll(
            first.CheckAsync("otp-generate", "user", 2, TimeSpan.FromMinutes(1)),
            second.CheckAsync("otp-generate", "user", 2, TimeSpan.FromMinutes(1)),
            first.CheckAsync("otp-generate", "user", 2, TimeSpan.FromMinutes(1)));

        Assert.Equal(2, decisions.Count(x => x.Allowed));
        Assert.Single(decisions, decision => !decision.Allowed);
        Assert.All(decisions, decision => Assert.True(decision.UsedRedis));
    }

    [Fact]
    public async Task RateLimiter_RedisFailure_FailsClosedWhenConfigured()
    {
        var limiter = CreateLimiter(new MemoryRedisStore(throwOnAccess: true), failClosed: true);

        var decision = await limiter.CheckAsync("otp-generate", "user", 5, TimeSpan.FromMinutes(1));

        Assert.False(decision.Allowed);
        Assert.False(decision.UsedRedis);
        Assert.True(decision.Count > decision.Limit);
    }

    [Fact]
    public void ProductionSecurityPolicy_RejectsConnectionWithoutTlsOrAclUser()
    {
        var services = BuildStartupServices(new Dictionary<string, string?>
        {
            ["Redis:Enabled"] = "true",
            ["Redis:ConnectionString"] = "127.0.0.1:6379,password=test",
            ["Redis:RequireTls"] = "true",
            ["Redis:RequireAclUser"] = "true"
        });
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptions<CacheOptions>>().Value);
    }

    [Fact]
    public async Task ProductionSecurityPolicy_AcceptsTlsAndNamedAclUserForBothEndpoints()
    {
        var services = BuildStartupServices(new Dictionary<string, string?>
        {
            ["Redis:Enabled"] = "true",
            ["Redis:ConnectionString"] = "cache.example:6380,ssl=true,user=icscore-api,password=test",
            ["Redis:CoordinationConnectionString"] = "coordination.example:6380,ssl=true,user=icscore-api,password=test",
            ["Redis:RequireTls"] = "true",
            ["Redis:RequireAclUser"] = "true"
        });
        await using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<CacheOptions>>().Value;
        var connections = provider.GetRequiredService<IRedisConnectionProvider>();

        Assert.True(options.RequireTls);
        Assert.True(options.RequireAclUser);
        Assert.True(connections.UsesDedicatedCoordinationConnection);
    }

    [Fact]
    public void TestSuite_ContainsNoRuntimeSkipPath()
    {
        var repositoryRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../"));
        var source = string.Join(
            '\n',
            Directory.GetFiles(Path.Combine(repositoryRoot, "UserApi.Tests"), "*.cs")
                .Select(File.ReadAllText));
        var assertSkip = string.Concat("Assert", ".Skip");
        var skippableFact = string.Concat("[", "SkippableFact");

        Assert.DoesNotContain(assertSkip, source, StringComparison.Ordinal);
        Assert.DoesNotContain(skippableFact, source, StringComparison.Ordinal);
    }

    private static RedisCacheService CreateCache(IRedisStore store)
    {
        var options = Options.Create(new CacheOptions
        {
            FailureFallbackEnabled = true,
            MaxFailureDelayMs = 500,
            FailureCircuitBreakSeconds = 1,
            TtlJitterPercent = 0
        });
        return new RedisCacheService(
            store,
            new RedisKeyFactory(new TestHostEnvironment(), options),
            new RedisCacheSerializer(),
            new CacheTtlPolicy(options),
            new RedisTelemetry(),
            options,
            NullLogger<RedisCacheService>.Instance);
    }

    private static RedisRateLimiter CreateLimiter(IRedisRateLimitStore store, bool failClosed = true)
    {
        var options = Options.Create(new CacheOptions
        {
            Enabled = true,
            DistributedRateLimitingEnabled = true,
            RateLimitFailClosedOnRedisFailure = failClosed
        });
        return new RedisRateLimiter(
            store,
            new RedisKeyFactory(new TestHostEnvironment(), options),
            new TestRedisConnectionProvider(true),
            new RedisTelemetry(),
            options,
            NullLogger<RedisRateLimiter>.Instance);
    }

    private static ServiceCollection BuildStartupServices(Dictionary<string, string?> redisSettings)
    {
        var settings = new Dictionary<string, string?>(redisSettings)
        {
            ["Redis:SignalRBackplaneEnabled"] = "false",
            ["JwtConfig:Secret"] = "test-only-jwt-secret-at-least-32-bytes",
            ["ConnectionStrings:DevConnection"] = "Host=127.0.0.1;Database=test;Username=test",
            ["ConnectionStrings:HangfireConnection"] = "Host=127.0.0.1;Database=test;Username=test",
            ["Fulfillment:BaseUrl"] = "http://127.0.0.1",
            ["CardSecurity:FingerprintKey"] = "test-only-fingerprint-key-32-bytes"
        };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton<Microsoft.Extensions.Hosting.IHostEnvironment>(new TestHostEnvironment());
        new Startup(configuration).ConfigureServices(services);
        return services;
    }

    private sealed record CacheSample(string Name, int Count);
}
