using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Domain.Fleet;
using UserApi.Core.Interfaces.ServiceAreas;
using UserApi.Data;
using UserApi.Core.Models.DTOs.Fleet;

namespace UserApi.Services.Fleet;

public sealed class FleetSnapshotService(
    ApiDbContext db,
    IServiceAreaGeometryService geometryService)
{
    public async Task<MissionSnapshotDto> CreateAsync(
        FleetMission mission,
        CancellationToken ct = default)
    {
        if (mission.DriverId is not int driverId ||
            mission.VehicleId is not int vehicleId ||
            mission.ServiceAreaId is not int areaId ||
            mission.ShiftStart is not { } shiftStart ||
            mission.ShiftEnd is not { } shiftEnd)
        {
            throw new InvalidOperationException("Mission assignment is incomplete.");
        }

        var assignment = await (
            from driver in db.Drivers.AsNoTracking()
            from vehicle in db.Vehicles.AsNoTracking()
            from area in db.ServiceAreas.AsNoTracking()
            where driver.DriverId == driverId && vehicle.VehicleId == vehicleId &&
                  area.ServiceAreaId == areaId
            select new
            {
                Driver = new MissionDriverDto(driver.DriverId, driver.FullName, driver.LicenseNumber),
                Vehicle = new MissionVehicleDto(vehicle.VehicleId, vehicle.RegistrationPlate, vehicle.Model),
                AreaId = area.ServiceAreaId,
                area.Name,
                area.Code,
                area.GeometryVersion,
                area.Geometry
            }).SingleAsync(ct);

        using var document = JsonDocument.Parse(geometryService.ToGeoJson(assignment.Geometry));
        return new MissionSnapshotDto(
            mission.Id,
            mission.Name,
            mission.Status,
            mission.Revision,
            assignment.Driver,
            assignment.Vehicle,
            new MissionServiceAreaDto(assignment.AreaId, assignment.Name, assignment.Code,
                assignment.GeometryVersion, document.RootElement.Clone()),
            new MissionShiftDto(shiftStart.ToUniversalTime(), shiftEnd.ToUniversalTime()));
    }
}
