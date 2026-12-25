using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using UserApi.Controllers;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Models.DTOs.Fleet;
using UserApi.Core.Models.ServiceAreas;
using UserApi.Services.Fleet;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class FleetManagementTests(PostgresFixture fixture)
{
    [Fact]
    public async Task DriverAndVehicleRegistration_PersistsAssociationsFromBothSides()
    {
        var ct = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..12];
        await using var writeDb = fixture.CreateDbContext();
        var write = new AdminFleetController(new FleetService(writeDb));
        var driver = Created(await write.RegisterDriver(new(" Sara ", $"A-{suffix}"), ct));
        var otherDriver = Created(await write.RegisterDriver(new("Ali", $"B-{suffix}"), ct));
        var vehicle = Created(await write.RegisterVehicle(new($"A-{suffix}", " L90 "), ct));
        var otherVehicle = Created(await write.RegisterVehicle(new($"B-{suffix}"), ct));

        await using var readDb = fixture.CreateDbContext();
        var read = new AdminFleetController(new FleetService(readDb));
        await Task.WhenAll(
            write.AssignVehicle(driver.DriverId, vehicle.VehicleId, ct),
            read.AssignVehicle(driver.DriverId, vehicle.VehicleId, ct));
        await write.AssignVehicle(driver.DriverId, otherVehicle.VehicleId, ct);
        await write.AssignVehicle(otherDriver.DriverId, vehicle.VehicleId, ct);

        Assert.Equal([vehicle.VehicleId, otherVehicle.VehicleId], (await read.GetDriver(driver.DriverId, ct)).VehicleIds);
        Assert.Equal([driver.DriverId, otherDriver.DriverId], (await read.GetVehicle(vehicle.VehicleId, ct)).DriverIds);
        Assert.Contains(await read.ListDrivers(ct), item => item.DriverId == driver.DriverId && item.FullName == "Sara");
        Assert.Contains(await read.ListVehicles(ct), item => item.VehicleId == vehicle.VehicleId);

        var updatedDriver = await write.UpdateDriver(driver.DriverId, new("Sara A.", driver.LicenseNumber), ct);
        var updatedVehicle = await write.UpdateVehicle(vehicle.VehicleId, new($"C-{suffix}"), ct);
        Assert.Equal("Sara A.", updatedDriver.FullName);
        Assert.Equal($"C-{suffix}".ToUpperInvariant(), updatedVehicle.RegistrationPlate);
        Assert.Equal("L90", updatedVehicle.Model);
        Assert.Equal([driver.DriverId, otherDriver.DriverId], updatedVehicle.DriverIds);

        await write.UnassignVehicle(driver.DriverId, vehicle.VehicleId, ct);
        await write.UnassignVehicle(driver.DriverId, vehicle.VehicleId, ct);
        Assert.Equal([otherDriver.DriverId], (await read.GetVehicle(vehicle.VehicleId, ct)).DriverIds);

        await write.DeleteVehicle(otherVehicle.VehicleId, ct);
        Assert.Empty((await read.GetDriver(driver.DriverId, ct)).VehicleIds);
        await write.DeleteDriver(otherDriver.DriverId, ct);
        Assert.Empty((await read.GetVehicle(vehicle.VehicleId, ct)).DriverIds);
    }

    [Fact]
    public async Task FleetConstraints_RejectDuplicateRegistrationsAndOrphanAssignments()
    {
        var ct = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..12];
        await using var db = fixture.CreateDbContext();
        var fleet = new FleetService(db);
        var driver = await fleet.RegisterDriverAsync(new("Sara", $"abc-{suffix}"), ct);
        var vehicle = await fleet.RegisterVehicleAsync(new($"abc-{suffix}"), ct);

        var duplicateLicense = await Assert.ThrowsAsync<BusinessException>(() =>
            fleet.RegisterDriverAsync(new("Ali", $" ABC-{suffix.ToUpperInvariant()} "), ct));
        Assert.Equal(FleetErrors.LicenseAlreadyExists.Code, duplicateLicense.Code);

        var duplicatePlate = await Assert.ThrowsAsync<BusinessException>(() =>
            fleet.RegisterVehicleAsync(new($" ABC-{suffix.ToUpperInvariant()} "), ct));
        Assert.Equal(FleetErrors.PlateAlreadyExists.Code, duplicatePlate.Code);

        var missingDriver = await Assert.ThrowsAsync<BusinessException>(() =>
            fleet.AssignVehicleAsync(0, vehicle.VehicleId, ct));
        Assert.Equal(FleetErrors.DriverNotFound.Code, missingDriver.Code);

        var missingVehicle = await Assert.ThrowsAsync<BusinessException>(() =>
            fleet.AssignVehicleAsync(driver.DriverId, 0, ct));
        Assert.Equal(FleetErrors.VehicleNotFound.Code, missingVehicle.Code);
        Assert.False(await db.DriverVehicles.AnyAsync(
            x => x.DriverId == driver.DriverId || x.VehicleId == vehicle.VehicleId, ct));
    }

    [Fact]
    public async Task DriverAssignments_ReplaceAtomicallyAndRespectServiceAreaStatus()
    {
        var ct = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..12];
        await using var db = fixture.CreateDbContext();
        var fleet = new FleetService(db);
        var driver = await fleet.RegisterDriverAsync(new("Kasra Abadian", $"TEST-{suffix}"), ct);
        var vehicle = await fleet.RegisterVehicleAsync(new($"TEST-{suffix}", "L90"), ct);
        var north = NewArea($"North-{suffix}", true);
        var west = NewArea($"West-{suffix}", true);
        var inactive = NewArea($"Inactive-{suffix}", false);
        db.ServiceAreas.AddRange(north, west, inactive);
        await db.SaveChangesAsync(ct);

        var assignments = new DriverAssignmentsRequest(
            [vehicle.VehicleId], [west.ServiceAreaId, north.ServiceAreaId, west.ServiceAreaId]);
        await using var concurrentDb = fixture.CreateDbContext();
        await Task.WhenAll(
            fleet.ReplaceAssignmentsAsync(driver.DriverId, assignments, ct),
            new FleetService(concurrentDb).ReplaceAssignmentsAsync(driver.DriverId, assignments, ct));

        var rejected = await Assert.ThrowsAsync<BusinessException>(() =>
            fleet.ReplaceAssignmentsAsync(driver.DriverId, new([], [inactive.ServiceAreaId]), ct));
        Assert.Equal(FleetErrors.ServiceAreaUnavailable.Code, rejected.Code);
        var saved = await fleet.GetDriverAsync(driver.DriverId, ct);
        Assert.Equal([vehicle.VehicleId], saved.VehicleIds);
        Assert.Equal([north.ServiceAreaId, west.ServiceAreaId], saved.ServiceAreaIds);

        north.IsActive = false;
        west.IsDeleted = true;
        await db.SaveChangesAsync(ct);
        Assert.Equal([north.ServiceAreaId], (await fleet.GetDriverAsync(driver.DriverId, ct)).ServiceAreaIds);
        Assert.DoesNotContain(await fleet.ListServiceAreasAsync(ct), area => area.ServiceAreaId == west.ServiceAreaId);

        var retained = await fleet.ReplaceAssignmentsAsync(driver.DriverId, new([], [north.ServiceAreaId]), ct);
        Assert.Empty(retained.VehicleIds);
        Assert.Equal([north.ServiceAreaId], retained.ServiceAreaIds);
        var cleared = await fleet.ReplaceAssignmentsAsync(driver.DriverId, new([], []), ct);
        Assert.Empty(cleared.ServiceAreaIds);
        Assert.False(await db.DriverServiceAreas.AnyAsync(x => x.DriverId == driver.DriverId, ct));
    }

    private static ServiceArea NewArea(string code, bool isActive)
    {
        var geometry = NtsGeometryServices.Instance.CreateGeometryFactory(4326).CreatePolygon(
            [new Coordinate(51.3, 35.7), new Coordinate(51.4, 35.7), new Coordinate(51.4, 35.8),
                new Coordinate(51.3, 35.8), new Coordinate(51.3, 35.7)]);

        return new ServiceArea { Code = code, Name = code, IsActive = isActive, Geometry = geometry };
    }

    private static T Created<T>(ActionResult<T> result) =>
        Assert.IsType<T>(Assert.IsType<CreatedAtActionResult>(result.Result).Value);
}
