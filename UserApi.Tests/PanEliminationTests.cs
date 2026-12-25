using Microsoft.EntityFrameworkCore;
using UserApi.Core.Models;
using UserApi.Core.Models.Inventory;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class PanEliminationTests(PostgresFixture fixture)
{
    [Fact]
    public async Task FeesSchema_HasNoFullPanColumns_AndRejectsPanInLastFourFields()
    {
        await using var db = fixture.CreateDbContext();

        var forbiddenColumns = await db.Database.SqlQueryRaw<string>(
                """
                SELECT "column_name" AS "Value"
                FROM information_schema.columns
                WHERE table_schema = 'public'
                  AND table_name = 'Fees'
                  AND "column_name" IN ('SourceCardNumber', 'DestinationCardNumber', 'CardNumber', 'PAN')
                """)
            .ToListAsync();

        Assert.Empty(forbiddenColumns);

        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO "Fees"
                ("FeeAmount", "Date", "TransactionId", "SourceCardLastFour", "DestinationCardLastFour")
            VALUES
                (1, CURRENT_TIMESTAMP, 'pan-negative-test', '6037991234567890', '7890')
            """));
    }

    [Fact]
    public void FeePersistenceModel_ContainsOnlyLastFourCardMetadata()
    {
        var propertyNames = typeof(Fee).GetProperties().Select(property => property.Name).ToArray();

        Assert.DoesNotContain("SourceCardNumber", propertyNames);
        Assert.DoesNotContain("DestinationCardNumber", propertyNames);
        Assert.Contains("SourceCardLastFour", propertyNames);
        Assert.Contains("DestinationCardLastFour", propertyNames);
    }
}

[Collection(nameof(PostgresCollection))]
public sealed class InventoryStateConstraintTests(PostgresFixture fixture)
{
    [Fact]
    public async Task InventoryReservation_DatabaseRejectsUnknownAndInvalidTransitionStatuses()
    {
        await using var db = fixture.CreateDbContext();
        var reservation = new InventoryReservation
        {
            ReservationNumber = $"constraint-{Guid.NewGuid():N}"[..32],
            Status = InventoryReservationStatus.Active,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddMinutes(15),
            PayloadHash = new string('a', 64)
        };
        db.InventoryReservations.Add(reservation);
        await db.SaveChangesAsync();

        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync(
            """UPDATE "InventoryReservations" SET "Status" = 999 WHERE "InventoryReservationId" = {0}""",
            reservation.InventoryReservationId));

        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync(
            """UPDATE "InventoryReservations" SET "Status" = 0 WHERE "InventoryReservationId" = {0}""",
            reservation.InventoryReservationId));
    }
}
