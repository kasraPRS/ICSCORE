using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using UserApi.Controllers;
using UserApi.Core.Domain.Delivery.Entities;
using UserApi.Core.Exceptions;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs.Fleet;
using UserApi.Core.Models.ServiceAreas;
using UserApi.Services.Fleet;

namespace UserApi.Tests;

public sealed class FleetMissionAuthorizationTests
{
    [Fact]
    public void EveryMissionRouteRequiresAdmin()
    {
        var actions = typeof(AdminFleetController).GetMethods()
            .SelectMany(method => method.GetCustomAttributes(false).OfType<Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute>()
                .Where(route => route.Template?.StartsWith("missions", StringComparison.Ordinal) == true)
                .Select(_ => method)).ToArray();

        Assert.Equal(16, actions.Length);
        Assert.All(actions, action => Assert.Contains(action.GetCustomAttributes(false).OfType<AuthorizeAttribute>(),
            auth => auth.Roles == "Admin"));
    }
}

[Collection(nameof(PostgresCollection))]
public sealed class FleetMissionTests(PostgresFixture fixture)
{
    [Fact]
    public async Task DispatchWithoutDevice_ValidatesAvailability_AndCompletesAcrossRevisions()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = fixture.CreateDbContext();
        var service = new FleetMissionService(db);
        var assignment = await CreateAssignmentAsync(db, ct);
        var mission = await service.CreateAsync(new("Hardware-independent route", assignment), ct);
        Assert.Equal(assignment, mission.Assignment);
        await service.SetActiveAsync(mission.Id, true, ct);

        var date = DateOnly.FromDateTime(assignment.ShiftStart.UtcDateTime);
        var slot = DeliveryDaySlot.CreateCustom(date, new(10, 0), new(11, 0), 10);
        var outsideWindow = DeliveryDaySlot.CreateCustom(date.AddDays(1), new(10, 0), new(11, 0), 10);
        db.DeliveryDaySlots.AddRange(slot, outsideWindow);
        var first = Order(51m, "Paid");
        var second = Order(51.5m, "Paid");
        var outside = Order(52.5m, "Paid");
        var unpaid = Order(51.5m, "Pending");
        var later = Order(51.5m, "Paid");
        db.CustomerOrders.AddRange(first, second, outside, unpaid, later);
        await db.SaveChangesAsync(ct);
        foreach (var order in new[] { first, second, outside, unpaid, later })
        {
            var window = order == later ? outsideWindow : slot;
            order.DeliverySchedule = OrderDeliverySchedule.CreateDefault(order.CustomerOrderId,
                order == later ? date.AddDays(1) : date, new(10, 0), 1, [window], null);
        }
        await db.SaveChangesAsync(ct);

        var reasons = (await service.AllocationsAsync(mission.Id, ct)).ToDictionary(x => x.OrderId, x => x.PendingReason);
        Assert.Null(reasons[first.CustomerOrderId]);
        Assert.Equal("OUTSIDE_SERVICE_AREA", reasons[outside.CustomerOrderId]);
        Assert.Equal("PAYMENT_REQUIRED", reasons[unpaid.CustomerOrderId]);
        Assert.Equal("DELIVERY_WINDOW_MISMATCH", reasons[later.CustomerOrderId]);

        var original = await service.PublishAsync(mission.Id,
            new(35.5, 51.5, [second.CustomerOrderId, first.CustomerOrderId]), ct);
        Assert.Equal(new[] { first.CustomerOrderId, second.CustomerOrderId }.Order(),
            original.Stops.Select(x => x.OrderId));
        Assert.Single(original.Areas);
        var revised = await service.ReplanAsync(mission.Id, null, ct);
        Assert.Equal(original.StartLng, revised.StartLng);
        Assert.Equal(original.Revision + 1, revised.Revision);

        var at = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        await service.CompleteAsync(mission.Id, revised.Revision, first.CustomerOrderId, new(at), ct);
        var earlier = at.AddSeconds(-1);
        var completion = await service.CompleteAsync(mission.Id, original.Revision, first.CustomerOrderId, new(earlier), ct);
        Assert.Equal(earlier, completion.CompletedAt);
        var current = await service.GetPlanAsync(mission.Id, null, ct);
        Assert.Equal(earlier, current!.Stops.Single(x => x.OrderId == first.CustomerOrderId).CompletedAt);
        Assert.Equal(first.Status, (await db.CustomerOrders.AsNoTracking()
            .SingleAsync(x => x.CustomerOrderId == first.CustomerOrderId, ct)).Status);
        Assert.DoesNotContain(await service.CandidatesAsync(mission.Id, ct), x => x.OrderId == first.CustomerOrderId);

        await service.SetActiveAsync(mission.Id, false, ct);
        Assert.Equal("Released", (await service.ReleaseAsync(mission.Id, ct)).Status);
        Assert.Null((await service.GetAsync(mission.Id, ct)).Assignment);
        Assert.Contains(await service.HistoryAsync(mission.Id, ct), x => x.Action == "Release" && x.Assignment == assignment);
        Assert.False(await db.KivoUnits.AnyAsync(x => x.Id == mission.Id, ct));
    }

    [Fact]
    public async Task SimultaneousPublish_AllocatesOnce_AndRetirementAllowsReallocation()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = fixture.CreateDbContext();
        var service = new FleetMissionService(db);
        var first = await service.CreateAsync(new("First", await CreateAssignmentAsync(db, ct)), ct);
        var second = await service.CreateAsync(new("Second", await CreateAssignmentAsync(db, ct)), ct);
        await service.SetActiveAsync(first.Id, true, ct);
        await service.SetActiveAsync(second.Id, true, ct);
        var date = DateOnly.FromDateTime(first.Assignment!.ShiftStart.UtcDateTime);
        var slot = DeliveryDaySlot.CreateCustom(date, new(12, 0), new(13, 0), 10);
        var order = Order(51.5m, "Paid");
        db.AddRange(slot, order);
        await db.SaveChangesAsync(ct);
        order.DeliverySchedule = OrderDeliverySchedule.CreateDefault(order.CustomerOrderId, date, new(12, 0), 1, [slot], null);
        await db.SaveChangesAsync(ct);
        var request = new FleetPublishPlanRequest(35.5, 51.5, [order.CustomerOrderId]);

        async Task<FleetMissionPlanResponse?> TryPublish(Guid id)
        {
            await using var concurrent = fixture.CreateDbContext();
            try
            {
                return await new FleetMissionService(concurrent).PublishAsync(id, request, ct);
            }
            catch (BusinessException ex) when (ex.Code == "FLEET_ORDER_UNAVAILABLE")
            {
                return null;
            }
        }

        var outcomes = await Task.WhenAll(TryPublish(first.Id), TryPublish(second.Id));
        var winner = Assert.Single(outcomes.OfType<FleetMissionPlanResponse>());
        var other = winner.MissionId == first.Id ? second.Id : first.Id;
        await using var fresh = fixture.CreateDbContext();
        var followUp = new FleetMissionService(fresh);
        await followUp.SetActiveAsync(winner.MissionId, false, ct);
        var next = await followUp.PublishAsync(other, request, ct);
        Assert.Single(next.Stops);
        var stale = await Assert.ThrowsAsync<BusinessException>(() =>
            followUp.CompleteAsync(winner.MissionId, winner.Revision, order.CustomerOrderId, null, ct));
        Assert.Equal("FLEET_STOP_UNAVAILABLE", stale.Code);
        Assert.Equal(1, await fresh.FleetMissionStops.CountAsync(x => x.OrderId == order.CustomerOrderId && x.IsCurrent, ct));
    }

    private static async Task<FleetMissionAssignment> CreateAssignmentAsync(UserApi.Data.ApiDbContext db, CancellationToken ct)
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var fleet = new FleetService(db);
        var driver = await fleet.RegisterDriverAsync(new("Fleet driver", suffix), ct);
        var vehicle = await fleet.RegisterVehicleAsync(new(suffix), ct);
        var geometry = NtsGeometryServices.Instance.CreateGeometryFactory(4326);
        var area = new ServiceArea
        {
            Name = $"Fleet {suffix}", Code = suffix, TimeZoneId = "UTC",
            Geometry = geometry.CreateMultiPolygon([geometry.CreatePolygon([
                new Coordinate(51, 35), new Coordinate(52, 35), new Coordinate(52, 36),
                new Coordinate(51, 36), new Coordinate(51, 35)])])
        };
        db.ServiceAreas.Add(area);
        await db.SaveChangesAsync(ct);
        await fleet.ReplaceAssignmentsAsync(driver.DriverId, new([vehicle.VehicleId], [area.ServiceAreaId]), ct);
        var start = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(37));
        return new(driver.DriverId, vehicle.VehicleId, area.ServiceAreaId, start, start.AddDays(1));
    }

    private static CustomerOrder Order(decimal longitude, string payment) => new()
    {
        ReceiverName = "Test", ReceiverLastName = "Test", ReceiverCellNumber = "09120000000", ReceiverAddress = "Test",
        ReceiverZipCode = "1234567890", GeoNameId = "Test", Latitude = 35.5m, Longitude = longitude, PaymentStatus = payment
    };
}
