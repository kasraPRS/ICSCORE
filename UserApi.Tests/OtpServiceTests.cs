using Microsoft.EntityFrameworkCore;
using UserApi.Data;
using UserApi.Data.Repositories;
using UserApi.Services;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class OtpServiceTests
{
    private readonly PostgresFixture _fixture;

    public OtpServiceTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task VerifyOtpAsync_MarksOtpAsUsedAndRejectsReplay()
    {
        await using var db = _fixture.CreateDbContext();
        await db.Otps.ExecuteDeleteAsync();
        var service = CreateService(db);
        var code = await service.GenerateOtpAsync("09120000000", "otp-user");

        var firstAttempt = await service.VerifyOtpAsync("otp-user", code);
        var replayAttempt = await service.VerifyOtpAsync("otp-user", code);

        Assert.True(firstAttempt);
        Assert.False(replayAttempt);
        var storedOtp = await db.Otps.AsNoTracking().SingleAsync(x => x.UserId == "otp-user");
        Assert.True(storedOtp.IsUsed);
        Assert.NotEqual(code, storedOtp.Code);
        Assert.False(string.IsNullOrWhiteSpace(storedOtp.Salt));
    }

    [Fact]
    public async Task VerifyOtpAsync_RejectsExpiredOtp()
    {
        await using var db = _fixture.CreateDbContext();
        await db.Otps.ExecuteDeleteAsync();
        var service = CreateService(db);
        var code = await service.GenerateOtpAsync("09120000001", "expired-otp-user");
        await db.Otps
            .Where(x => x.UserId == "expired-otp-user")
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.ExpiryTime, DateTime.UtcNow.AddMinutes(-1)));

        var result = await service.VerifyOtpAsync("expired-otp-user", code);

        Assert.False(result);
    }

    [Fact]
    public async Task GenerateOtpAsync_StoresSaltedHashInsteadOfPlaintextOtp()
    {
        await using var db = _fixture.CreateDbContext();
        await db.Otps.ExecuteDeleteAsync();
        var service = CreateService(db);

        var code = await service.GenerateOtpAsync("09120000002", "hashed-otp-user");

        var storedOtp = await db.Otps.AsNoTracking().SingleAsync(x => x.UserId == "hashed-otp-user");
        Assert.Matches("^\\d{6}$", code);
        Assert.NotEqual(code, storedOtp.Code);
        Assert.NotEmpty(storedOtp.Salt);
        Assert.True(await service.VerifyOtpAsync("hashed-otp-user", code));
    }

    [Fact]
    public async Task VerifyOtpAsync_WhenTwoRequestsRace_ConsumesOtpOnce()
    {
        await using (var setupDb = _fixture.CreateDbContext())
        {
            await setupDb.Otps.ExecuteDeleteAsync();
            var setupService = CreateService(setupDb);
            var code = await setupService.GenerateOtpAsync("09120000003", "concurrent-otp-user");

            await using var firstDb = _fixture.CreateDbContext();
            await using var secondDb = _fixture.CreateDbContext();
            var firstService = CreateService(firstDb);
            var secondService = CreateService(secondDb);

            var results = await Task.WhenAll(
                firstService.VerifyOtpAsync("concurrent-otp-user", code),
                secondService.VerifyOtpAsync("concurrent-otp-user", code));

            Assert.Equal(1, results.Count(x => x));
            Assert.Equal(1, results.Count(x => !x));
        }

        await using var verifyDb = _fixture.CreateDbContext();
        Assert.True(await verifyDb.Otps.AsNoTracking().Where(x => x.UserId == "concurrent-otp-user").Select(x => x.IsUsed).SingleAsync());
    }

    [Fact]
    public async Task VerifyOtpAsync_AllowsValidCodeBeforeAttemptLimit()
    {
        await using var db = _fixture.CreateDbContext();
        await db.Otps.ExecuteDeleteAsync();
        var service = CreateService(db);
        var code = await service.GenerateOtpAsync("09120000004", "attempt-window-user");

        for (var i = 0; i < 4; i++)
        {
            Assert.False(await service.VerifyOtpAsync("attempt-window-user", "000000"));
        }

        Assert.True(await service.VerifyOtpAsync("attempt-window-user", code));

        var storedOtp = await db.Otps.AsNoTracking().SingleAsync(x => x.UserId == "attempt-window-user");
        Assert.Equal(4, storedOtp.AttemptCount);
        Assert.True(storedOtp.IsUsed);
    }

    [Fact]
    public async Task VerifyOtpAsync_LocksOtpAfterMaximumFailedAttempts()
    {
        await using var db = _fixture.CreateDbContext();
        await db.Otps.ExecuteDeleteAsync();
        var service = CreateService(db);
        var code = await service.GenerateOtpAsync("09120000005", "attempt-lock-user");

        for (var i = 0; i < 5; i++)
        {
            Assert.False(await service.VerifyOtpAsync("attempt-lock-user", "000000"));
        }

        Assert.False(await service.VerifyOtpAsync("attempt-lock-user", code));

        var storedOtp = await db.Otps.AsNoTracking().SingleAsync(x => x.UserId == "attempt-lock-user");
        Assert.Equal(5, storedOtp.AttemptCount);
        Assert.True(storedOtp.IsUsed);
    }

    private static OtpService CreateService(ApiDbContext db) =>
        new(new OtpRepository(db));
}
