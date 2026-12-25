using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UserApi.Controllers;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs;
using UserApi.Core.Models.Icsco;
using UserApi.Core.Services;
using UserApi.Data;
using UserApi.Services;
using UserApi.Services.Cache;

namespace UserApi.Tests;

public sealed class CardAndCacheTests
{
    [Fact]
    public async Task CardController_RejectsShortNumbersBeforeAccessingDependencies()
    {
        var controller = new CardController(null!, null!);

        var result = await controller.CheckCardPrefix(
            new CheckCardPrefixRequest { CardNumber = "123" }, TestContext.Current.CancellationToken);

        var response = Assert.IsType<CheckCardPrefixResponseDto>(Assert.IsType<BadRequestObjectResult>(result).Value);
        Assert.False(response.IsValid);
        Assert.Contains("at least 6 digits", response.Message);
    }

    [Fact]
    public async Task NullCacheService_GetOrSetAlwaysUsesFactory()
    {
        var cache = new NullCacheService();
        var calls = 0;

        var first = await cache.GetOrSetAsync("key", _ =>
        {
            calls++;
            return Task.FromResult<string?>("value");
        });
        var second = await cache.GetOrSetAsync("key", _ =>
        {
            calls++;
            return Task.FromResult<string?>("value");
        });

        Assert.Equal("value", first);
        Assert.Equal("value", second);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task RedisCacheService_RoundTripsJsonAndRemovesValue()
    {
        var store = new MemoryRedisStore();
        var options = Options.Create(new CacheOptions
        {
            DefaultTtlMinutes = 5,
            FailureFallbackEnabled = false,
            MaxFailureDelayMs = 500,
            FailureCircuitBreakSeconds = 1,
            TtlJitterPercent = 0
        });
        var cache = new RedisCacheService(
            store,
            new RedisKeyFactory(new TestHostEnvironment(), options),
            new RedisCacheSerializer(),
            new CacheTtlPolicy(options),
            new UserApi.Services.Observability.RedisTelemetry(),
            options,
            NullLogger<RedisCacheService>.Instance);

        await cache.SetAsync("sample", new CacheSample("icscore", 42));
        var stored = await cache.GetAsync<CacheSample>("sample");
        await cache.RemoveAsync("sample");
        var removed = await cache.GetAsync<CacheSample>("sample");

        Assert.Equal(new CacheSample("icscore", 42), stored);
        Assert.Null(removed);
    }

    private sealed record CacheSample(string Name, int Count);
}

[Collection(nameof(PostgresCollection))]
public sealed class CardModuleTests(PostgresFixture fixture)
{
    [Fact]
    public async Task CheckPrefix_ForwardsToVerifiedFinancialReferenceModule()
    {
        const string cardNumber = "6037991234567890";
        const string moduleKey = "financial-reference";
        var ct = TestContext.Current.CancellationToken;
        await using var db = fixture.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var now = DateTimeOffset.UtcNow;
        var authorization = new VerifiedModuleInstallationAuthorization
        {
            InstallationRequestId = now.Ticks,
            RequestId = Guid.NewGuid().ToString("N"),
            ModuleId = moduleKey,
            RuntimeInstanceId = "icscore-module-123",
            VerifiedAt = now,
            ExpiresAt = now.AddMinutes(5)
        };
        db.VerifiedModuleInstallationAuthorizations.Add(authorization);
        await db.SaveChangesAsync(ct);
        db.InstalledModules.Add(new InstalledModule
        {
            ModuleKey = moduleKey,
            InstalledAt = now,
            Status = "active",
            ActiveInstallationAuthorizationId = authorization.Id
        });
        await db.SaveChangesAsync(ct);

        var client = new RecordingModuleClient(cardNumber);
        var controller = new CardController(db, client);

        var result = await controller.CheckCardPrefix(new CheckCardPrefixRequest { CardNumber = cardNumber }, ct);

        var response = Assert.IsType<CheckCardPrefixResponseDto>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.True(response.IsValid);
        Assert.Equal("Matched by module", response.Message);
    }

    private sealed class RecordingModuleClient(string cardNumber) : HttpMessageHandler, IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            Assert.Equal("installed-module-runtime", name);
            return new HttpClient(this);
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("http://icscore-module-123:8080/v1/financial-reference/card-prefixes/check", request.RequestUri!.AbsoluteUri);
            var payload = await request.Content!.ReadFromJsonAsync<CheckCardPrefixRequest>(cancellationToken: ct);
            Assert.Equal(cardNumber, payload?.CardNumber);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new FinancialCardPrefixResponse(true, "Matched by module"))
            };
        }
    }
}

[Collection(nameof(PostgresCollection))]
public sealed class NotificationServiceTests
{
    private readonly PostgresFixture _fixture;

    public NotificationServiceTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task SendNotificationAsync_PersistsNotificationRequest()
    {
        await using var db = _fixture.CreateDbContext();
        await db.NotificationRequests.ExecuteDeleteAsync();
        db.Users.Add(new ApplicationUser
        {
            Id = "notification-user",
            UserName = "notification-user@example.com",
            NormalizedUserName = "NOTIFICATION-USER@EXAMPLE.COM",
            Email = "notification-user@example.com",
            NormalizedEmail = "NOTIFICATION-USER@EXAMPLE.COM"
        });
        await db.SaveChangesAsync();
        var service = new NotificationService(
            db,
            NullLogger<NotificationService>.Instance);

        await service.SendNotificationAsync("notification-user", "hello");

        var notification = await db.NotificationRequests.AsNoTracking().SingleAsync();
        Assert.Equal("notification-user", notification.UserId);
        Assert.Equal("hello", notification.Message);
    }
}
