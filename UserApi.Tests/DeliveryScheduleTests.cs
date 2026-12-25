using Microsoft.EntityFrameworkCore;
using UserApi.Core.Domain.Delivery.Entities;
using UserApi.Core.Domain.Delivery.Enums;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs.Delivery;
using UserApi.Core.Models.Orders;
using UserApi.Data;
using UserApi.Data.Repositories;
using UserApi.Services;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class DeliveryScheduleTests
{
    private readonly PostgresFixture _fixture;

    public DeliveryScheduleTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task GetAvailableDatesAsync_CreatesSlotsFromActiveWindows()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetDeliveryDataAsync(db);
        await SeedDeliveryDefaultsAsync(db);
        var service = CreateService(db);

        var response = await service.GetAvailableDatesAsync();

        Assert.True(response.Success);
        Assert.NotNull(response.Data);
        Assert.NotEmpty(response.Data);
        Assert.All(response.Data, date => Assert.True(date.AvailableSlotCount > 0));
    }

    [Fact]
    public async Task GetAvailableSlotsForDateAsync_RejectsDateOutsidePlanningWindow()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetDeliveryDataAsync(db);
        await SeedDeliveryDefaultsAsync(db);
        var service = CreateService(db);
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1).ToString("yyyy-MM-dd");

        var response = await service.GetAvailableSlotsForDateAsync(yesterday);

        Assert.False(response.Success);
        Assert.Equal(DeliveryErrors.DateOutOfPlanningWindow.Code, response.Code);
    }

    [Fact]
    public async Task ValidateScheduleAsync_CustomModeSortsSelectedSlots()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetDeliveryDataAsync(db);
        await SeedDeliveryDefaultsAsync(db);
        var service = CreateService(db);
        var firstDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        var secondDate = firstDate.AddDays(1);

        var response = await service.ValidateScheduleAsync(new ValidateDeliveryScheduleRequestDto
        {
            Mode = "custom",
            StartDate = firstDate.ToString("yyyy-MM-dd"),
            Slots =
            [
                new DeliverySlotRequestDto { Date = secondDate.ToString("yyyy-MM-dd"), Time = "10:00" },
                new DeliverySlotRequestDto { Date = firstDate.ToString("yyyy-MM-dd"), Time = "08:00" }
            ]
        });

        Assert.True(response.Success);
        Assert.NotNull(response.Data);
        Assert.Equal("custom", response.Data.Mode);
        Assert.Collection(
            response.Data.Slots,
            slot => Assert.Equal(firstDate.ToString("yyyy-MM-dd"), slot.Date),
            slot => Assert.Equal(secondDate.ToString("yyyy-MM-dd"), slot.Date));
    }

    [Fact]
    public async Task ValidateScheduleAsync_InvalidModeReturnsStructuredError()
    {
        await using var db = _fixture.CreateDbContext();
        await ResetDeliveryDataAsync(db);
        await SeedDeliveryDefaultsAsync(db);
        var service = CreateService(db);

        var response = await service.ValidateScheduleAsync(new ValidateDeliveryScheduleRequestDto
        {
            Mode = "unknown",
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2).ToString("yyyy-MM-dd")
        });

        Assert.False(response.Success);
        Assert.Equal(DeliveryErrors.InvalidSchedule.Code, response.Code);
    }

    [Fact]
    public async Task AttachScheduleToOrderAsync_OneCapacity_AllowsExactlyOneWinnerAcrossOneHundredRaces()
    {
        await using (var setup = _fixture.CreateDbContext())
        {
            await ResetDeliveryDataAsync(setup);
            setup.DeliveryPlanningPolicies.Add(DeliveryPlanningPolicy.CreateDefault());
            setup.DeliveryTimeWindows.Add(
                DeliveryTimeWindow.Create(
                    new TimeOnly(10, 0),
                    new TimeOnly(12, 0),
                    "Race",
                    1,
                    1,
                    "Race"));
            await setup.SaveChangesAsync();
        }

        var deliveryDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        var requestDate = deliveryDate.ToString("yyyy-MM-dd");

        for (var round = 0; round < 100; round++)
        {
            int firstOrderId;
            int secondOrderId;
            await using (var setup = _fixture.CreateDbContext())
            {
                var first = CreateOrder($"delivery-race-{round}-a");
                var second = CreateOrder($"delivery-race-{round}-b");
                setup.CustomerOrders.AddRange(first, second);
                await setup.SaveChangesAsync();
                firstOrderId = first.CustomerOrderId;
                secondOrderId = second.CustomerOrderId;
            }

            async Task<Exception?> ReserveAsync(int orderId)
            {
                try
                {
                    await using var contenderDb = _fixture.CreateDbContext();
                    var contender = CreateService(contenderDb);
                    await contender.AttachScheduleToOrderAsync(
                        orderId,
                        new ValidateDeliveryScheduleRequestDto
                        {
                            Mode = "custom",
                            StartDate = requestDate,
                            Slots =
                            [
                                new DeliverySlotRequestDto
                                {
                                    Date = requestDate,
                                    Time = "10:00"
                                }
                            ]
                        });
                    return null;
                }
                catch (Exception ex)
                {
                    return ex;
                }
            }

            var outcomes = await Task.WhenAll(
                ReserveAsync(firstOrderId),
                ReserveAsync(secondOrderId));

            Assert.Single(outcomes, outcome => outcome is null);
            var loser = Assert.Single(outcomes.OfType<BusinessException>());
            Assert.Equal(DeliveryErrors.SlotOverbooked.Code, loser.Code);

            await using var verify = _fixture.CreateDbContext();
            var slot = await verify.DeliveryDaySlots
                .AsNoTracking()
                .SingleAsync(x =>
                    x.DeliveryDate == deliveryDate &&
                    x.StartTime == new TimeOnly(10, 0));
            var activeReservations = await verify.DeliverySlotReservations
                .CountAsync(x =>
                    x.DeliveryDaySlotId == slot.DeliveryDaySlotId &&
                    (x.Status == DeliverySlotReservationStatus.Held ||
                     x.Status == DeliverySlotReservationStatus.Confirmed));

            Assert.Equal(1, slot.ReservedCount);
            Assert.Equal(1, activeReservations);

            await using var cleanupTransaction = await verify.Database.BeginTransactionAsync();
            await verify.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE "DeliverySlotReservations"
                SET "Status" = 3,
                    "ReleasedAt" = CURRENT_TIMESTAMP
                WHERE "DeliveryDaySlotId" = {slot.DeliveryDaySlotId}
                  AND "Status" IN (1, 2);

                UPDATE "DeliveryDaySlots"
                SET "ReservedCount" = 0
                WHERE "DeliveryDaySlotId" = {slot.DeliveryDaySlotId};
                """);
            await cleanupTransaction.CommitAsync();
        }
    }

    [Fact]
    public async Task ReleaseExpiredReservationsAsync_ConcurrentCalls_ReleaseCapacityExactlyOnce()
    {
        int orderId;
        var deliveryDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        await using (var setup = _fixture.CreateDbContext())
        {
            await ResetDeliveryDataAsync(setup);
            setup.DeliveryPlanningPolicies.Add(DeliveryPlanningPolicy.CreateDefault());
            setup.DeliveryTimeWindows.Add(
                DeliveryTimeWindow.Create(
                    new TimeOnly(10, 0),
                    new TimeOnly(12, 0),
                    "Expiry",
                    1,
                    1,
                    "Expiry"));
            var order = CreateOrder($"delivery-expiry-{Guid.NewGuid():N}");
            setup.CustomerOrders.Add(order);
            await setup.SaveChangesAsync();
            orderId = order.CustomerOrderId;
        }

        await using (var reservationDb = _fixture.CreateDbContext())
        {
            await CreateService(reservationDb).AttachScheduleToOrderAsync(
                orderId,
                new ValidateDeliveryScheduleRequestDto
                {
                    Mode = "custom",
                    StartDate = deliveryDate.ToString("yyyy-MM-dd"),
                    Slots =
                    [
                        new DeliverySlotRequestDto
                        {
                            Date = deliveryDate.ToString("yyyy-MM-dd"),
                            Time = "10:00"
                        }
                    ]
                });

            await reservationDb.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE "DeliverySlotReservations"
                SET "Status" = 1,
                    "ConfirmedAt" = NULL,
                    "HoldExpiresAt" = {DateTime.UtcNow.AddMinutes(-1)}
                WHERE "CustomerOrderId" = {orderId};
                """);
        }

        async Task ReleaseAsync()
        {
            await using var contenderDb = _fixture.CreateDbContext();
            await new DeliveryScheduleRepository(contenderDb).ReleaseExpiredReservationsAsync();
        }

        await Task.WhenAll(ReleaseAsync(), ReleaseAsync());

        await using var verify = _fixture.CreateDbContext();
        var reservation = await verify.DeliverySlotReservations
            .AsNoTracking()
            .SingleAsync(x => x.CustomerOrderId == orderId);
        var slot = await verify.DeliveryDaySlots
            .AsNoTracking()
            .SingleAsync(x => x.DeliveryDaySlotId == reservation.DeliveryDaySlotId);

        Assert.Equal(DeliverySlotReservationStatus.Expired, reservation.Status);
        Assert.Equal(0, slot.ReservedCount);
        Assert.Equal(
            0,
            await verify.DeliverySlotReservations.CountAsync(x =>
                x.DeliveryDaySlotId == slot.DeliveryDaySlotId &&
                (x.Status == DeliverySlotReservationStatus.Held ||
                 x.Status == DeliverySlotReservationStatus.Confirmed)));
    }

    private static DeliveryScheduleService CreateService(ApiDbContext db) =>
        new(new DeliveryScheduleRepository(db), db);

    private static async Task ResetDeliveryDataAsync(ApiDbContext db)
    {
        await db.OrderDeliveryScheduleItems.ExecuteDeleteAsync();
        await db.OrderDeliverySchedules.ExecuteDeleteAsync();
        await db.DeliverySlotReservations.ExecuteDeleteAsync();
        await db.DeliveryDaySlots.ExecuteDeleteAsync();
        await db.DeliveryBlackoutDates.ExecuteDeleteAsync();
        await db.DeliveryTimeWindows.ExecuteDeleteAsync();
        await db.DeliveryPlanningPolicies.ExecuteDeleteAsync();
    }

    private static async Task SeedDeliveryDefaultsAsync(ApiDbContext db)
    {
        db.DeliveryPlanningPolicies.Add(DeliveryPlanningPolicy.CreateDefault());
        db.DeliveryTimeWindows.AddRange(
            DeliveryTimeWindow.Create(new TimeOnly(8, 0), new TimeOnly(10, 0), "Early", 2, 1, "Early"),
            DeliveryTimeWindow.Create(new TimeOnly(10, 0), new TimeOnly(12, 0), "Morning", 2, 2, "Morning"));
        await db.SaveChangesAsync();
    }

    private static CustomerOrder CreateOrder(string userId) =>
        new()
        {
            UserId = null,
            ReceiverName = "Delivery",
            ReceiverLastName = "Race",
            ReceiverCellNumber = "09120000000",
            ReceiverAddress = "Test address",
            ReceiverZipCode = "1234567890",
            GeoNameId = "test",
            Status = CustomerOrderStatus.Submitted,
            Currency = "IRR",
            PaymentStatus = "Pending"
        };
}
