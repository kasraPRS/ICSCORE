using Microsoft.EntityFrameworkCore;
using Npgsql;
using UserApi.Core.Models;
using UserApi.Core.Models.Auth;
using UserApi.Core.Models.Inventory;
using UserApi.Core.Models.Orders;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class DataIntegrityHardeningTests
{
    private readonly PostgresFixture _fixture;

    public DataIntegrityHardeningTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task CriticalAuditHistories_RejectDirectUpdateAndDelete()
    {
        await using var db = _fixture.CreateDbContext();
        var user = NewUser($"audit-{Guid.NewGuid():N}");
        var order = NewOrder(user.Id);
        db.AddRange(user, order);
        await db.SaveChangesAsync();

        var history = new OrderStatusHistory
        {
            OrderId = order.CustomerOrderId,
            FromStatus = CustomerOrderStatus.Submitted,
            ToStatus = CustomerOrderStatus.SentToFulfillment,
            Trigger = OrderTransitionTrigger.CustomerCheckout,
            ActorType = OrderActorType.InternalSystem,
            StateVersion = 1,
            CorrelationId = $"audit-correlation-{Guid.NewGuid():N}",
            CreatedAtUtc = DateTime.UtcNow
        };
        db.OrderStatusHistories.Add(history);
        var inventoryAudit = new InventoryReservationAuditLog
        {
            Action = "Created",
            CreatedAt = DateTime.UtcNow
        };
        db.InventoryReservationAuditLogs.Add(inventoryAudit);
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                 UPDATE "OrderStatusHistories"
                 SET "Reason" = 'tampered'
                 WHERE "OrderStatusHistoryId" = {history.OrderStatusHistoryId}
                 """));

        await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                 DELETE FROM "InventoryReservationAuditLogs"
                 WHERE "InventoryReservationAuditLogId" = {inventoryAudit.InventoryReservationAuditLogId}
                 """));
    }

    [Fact]
    public async Task RequiredDomainForeignKeys_RejectOrphans()
    {
        await using var db = _fixture.CreateDbContext();
        var user = NewUser($"fk-{Guid.NewGuid():N}");
        var order = NewOrder(user.Id);
        var session = new AuthSession
        {
            UserId = user.Id,
            RefreshTokenHash = new string('a', 64),
            ExpiresAtUtc = DateTime.UtcNow.AddHours(1)
        };
        db.AddRange(user, order, session);
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                 UPDATE "CustomerOrders"
                 SET "UserId" = 'missing-user'
                 WHERE "CustomerOrderId" = {order.CustomerOrderId}
                 """));

        await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                 UPDATE "AuthSessions"
                 SET "ReplacedBySessionId" = {Guid.NewGuid()}
                 WHERE "AuthSessionId" = {session.AuthSessionId}
                 """));

        await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO "NotificationRequests" ("UserId", "Message")
                VALUES ('missing-user', 'must fail')
                """));
    }

    [Fact]
    public async Task TimestamptzDefault_RepresentsSameInstantAcrossSessionTimeZones()
    {
        await using var db = _fixture.CreateDbContext();
        await using var connection = new NpgsqlConnection(db.Database.GetConnectionString());
        await connection.OpenAsync();

        var before = DateTime.UtcNow;
        var utcValue = await InsertAuditTimestampAsync(connection, "UTC");
        var tehranValue = await InsertAuditTimestampAsync(connection, "Asia/Tehran");
        var after = DateTime.UtcNow;

        Assert.Equal(DateTimeKind.Utc, utcValue.Kind);
        Assert.Equal(DateTimeKind.Utc, tehranValue.Kind);
        Assert.InRange(utcValue, before.AddSeconds(-1), after.AddSeconds(1));
        Assert.InRange(tehranValue, before.AddSeconds(-1), after.AddSeconds(1));
        Assert.InRange((tehranValue - utcValue).Duration(), TimeSpan.Zero, TimeSpan.FromSeconds(2));
    }

    private static async Task<DateTime> InsertAuditTimestampAsync(NpgsqlConnection connection, string timeZone)
    {
        await using (var setTimeZone = new NpgsqlCommand($"SET TIME ZONE '{timeZone}'", connection))
            await setTimeZone.ExecuteNonQueryAsync();

        await using var insert = new NpgsqlCommand(
            """
            INSERT INTO "InventoryReservationAuditLogs" ("Action")
            VALUES ('UtcDefaultProbe')
            RETURNING "CreatedAt"
            """,
            connection);
        return (DateTime)(await insert.ExecuteScalarAsync())!;
    }

    private static ApplicationUser NewUser(string userId) => new()
    {
        Id = userId,
        UserName = $"{userId}@example.com",
        NormalizedUserName = $"{userId}@example.com".ToUpperInvariant(),
        Email = $"{userId}@example.com",
        NormalizedEmail = $"{userId}@example.com".ToUpperInvariant()
    };

    private static CustomerOrder NewOrder(string userId) => new()
    {
        UserId = userId,
        ReceiverName = "Integrity",
        ReceiverLastName = "Test",
        ReceiverCellNumber = "09120000000",
        ReceiverAddress = "Test address",
        ReceiverZipCode = "1234567890",
        GeoNameId = "test",
        Status = CustomerOrderStatus.Submitted,
        Currency = "IRR",
        PaymentStatus = "Pending"
    };
}
