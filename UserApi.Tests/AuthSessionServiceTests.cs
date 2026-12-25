using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.Exceptions;
using UserApi.Core.Models;
using UserApi.Data;
using UserApi.Helpers;
using UserApi.Services.Auth;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class AuthSessionServiceTests
{
    private readonly PostgresFixture _fixture;

    public AuthSessionServiceTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task CreateAsync_PersistsOnlyRefreshTokenHash()
    {
        var user = await SeedUserAsync();
        await using var db = _fixture.CreateDbContext();
        var service = CreateService(db);

        var tokens = await service.CreateAsync(user, ["Customer"]);

        var stored = await db.AuthSessions
            .AsNoTracking()
            .SingleAsync(session => session.AuthSessionId == tokens.SessionId);
        Assert.NotEmpty(tokens.AccessToken);
        Assert.True(tokens.RefreshToken.Length >= 80);
        Assert.Equal(64, stored.RefreshTokenHash.Length);
        Assert.DoesNotContain(tokens.RefreshToken, stored.RefreshTokenHash, StringComparison.Ordinal);
        Assert.DoesNotContain(
            tokens.RefreshToken,
            await db.AuthSessions
                .Where(session => session.AuthSessionId == tokens.SessionId)
                .Select(session => session.RefreshTokenHash)
                .SingleAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task RotateAsync_RotatesOnce_AndReuseRevokesTokenFamily()
    {
        var user = await SeedUserAsync();
        string originalToken;
        Guid originalSessionId;
        await using (var createDb = _fixture.CreateDbContext())
        {
            var original = await CreateService(createDb).CreateAsync(user, ["Customer"]);
            originalToken = original.RefreshToken;
            originalSessionId = original.SessionId;
        }

        string replacementToken;
        Guid replacementSessionId;
        await using (var rotateDb = _fixture.CreateDbContext())
        {
            var replacement = await CreateService(rotateDb).RotateAsync(originalToken);
            replacementToken = replacement.RefreshToken;
            replacementSessionId = replacement.SessionId;
            Assert.NotEqual(originalToken, replacementToken);
        }

        await using (var reuseDb = _fixture.CreateDbContext())
        {
            var exception = await Assert.ThrowsAsync<BusinessException>(
                () => CreateService(reuseDb).RotateAsync(originalToken));
            Assert.Equal("AUTH_REFRESH_TOKEN_REUSE_DETECTED", exception.Code);
        }

        await using var verifyDb = _fixture.CreateDbContext();
        var sessions = await verifyDb.AuthSessions
            .AsNoTracking()
            .Where(session =>
                session.AuthSessionId == originalSessionId ||
                session.AuthSessionId == replacementSessionId)
            .OrderBy(session => session.TokenVersion)
            .ToListAsync();
        Assert.Equal(2, sessions.Count);
        Assert.NotNull(sessions[0].RotatedAtUtc);
        Assert.All(sessions, session => Assert.NotNull(session.RevokedAtUtc));

        var revokedReplacement = await Assert.ThrowsAsync<BusinessException>(
            async () =>
            {
                await using var replacementDb = _fixture.CreateDbContext();
                await CreateService(replacementDb).RotateAsync(replacementToken);
            });
        Assert.Equal("AUTH_REFRESH_TOKEN_REUSE_DETECTED", revokedReplacement.Code);
    }

    [Fact]
    public async Task RotateAsync_ConcurrentRequests_OnlyOneRotationSucceeds()
    {
        var user = await SeedUserAsync();
        string refreshToken;
        await using (var createDb = _fixture.CreateDbContext())
        {
            refreshToken = (await CreateService(createDb).CreateAsync(user, ["Customer"])).RefreshToken;
        }

        async Task<string> RotateAsync()
        {
            try
            {
                await using var db = _fixture.CreateDbContext();
                await CreateService(db).RotateAsync(refreshToken);
                return "success";
            }
            catch (BusinessException exception)
            {
                return exception.Code;
            }
        }

        var results = await Task.WhenAll(RotateAsync(), RotateAsync());

        Assert.Equal(1, results.Count(result => result == "success"));
        Assert.Equal(1, results.Count(result => result == "AUTH_REFRESH_TOKEN_REUSE_DETECTED"));
    }

    [Fact]
    public async Task RevokeForUserAsync_DoesNotRevealOrRevokeAnotherUsersSession()
    {
        var owner = await SeedUserAsync();
        var attacker = await SeedUserAsync();
        Guid sessionId;
        await using (var createDb = _fixture.CreateDbContext())
        {
            sessionId = (await CreateService(createDb).CreateAsync(owner, ["Customer"])).SessionId;
        }

        await using (var revokeDb = _fixture.CreateDbContext())
        {
            var exception = await Assert.ThrowsAsync<BusinessException>(
                () => CreateService(revokeDb).RevokeForUserAsync(
                    sessionId,
                    attacker.Id,
                    "cross-user-attempt"));
            Assert.Equal("AUTH_SESSION_NOT_FOUND", exception.Code);
        }

        await using var verifyDb = _fixture.CreateDbContext();
        Assert.Null(
            await verifyDb.AuthSessions
                .Where(session => session.AuthSessionId == sessionId)
                .Select(session => session.RevokedAtUtc)
                .SingleAsync());
    }

    private async Task<ApplicationUser> SeedUserAsync()
    {
        await using var db = _fixture.CreateDbContext();
        var suffix = Guid.NewGuid().ToString("N");
        var user = new ApplicationUser
        {
            Id = $"auth-session-{suffix}",
            UserName = $"auth-session-{suffix}",
            NormalizedUserName = $"AUTH-SESSION-{suffix.ToUpperInvariant()}",
            Email = $"{suffix}@auth-session.test",
            NormalizedEmail = $"{suffix.ToUpperInvariant()}@AUTH-SESSION.TEST",
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N")
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static AuthSessionService CreateService(ApiDbContext db)
    {
        var jwtConfig = new JwtConfig
        {
            Secret = "test-only-auth-session-secret-at-least-thirty-two-bytes",
            ExpiryInDays = 1
        };
        return new AuthSessionService(
            db,
            new JwtHelper(jwtConfig, NullLogger<JwtHelper>.Instance),
            jwtConfig,
            new HttpContextAccessor(),
            Options.Create(new AuthSessionOptions
            {
                RefreshTokenLifetimeDays = 30,
                MaxActiveSessionsPerUser = 10
            }));
    }
}
