using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UserApi.Core.Domain.Fleet;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Models.DTOs.Fleet;
using UserApi.Data;

namespace UserApi.Services.Fleet;

public sealed class FleetService(
    ApiDbContext db)
{
    private static readonly Expression<Func<Driver, DriverResponse>> ToDriverResponse =
        driver => new DriverResponse(
            driver.DriverId,
            driver.FullName,
            driver.LicenseNumber,
            driver.VehicleAssignments.OrderBy(x => x.VehicleId).Select(x => x.VehicleId).ToArray(),
            driver.ServiceAreaAssignments.Where(x => !x.ServiceArea.IsDeleted)
                .OrderBy(x => x.ServiceAreaId).Select(x => x.ServiceAreaId).ToArray());

    private static readonly Expression<Func<Vehicle, VehicleResponse>> ToVehicleResponse =
        vehicle => new VehicleResponse(
            vehicle.VehicleId,
            vehicle.RegistrationPlate,
            vehicle.DriverAssignments.OrderBy(x => x.DriverId).Select(x => x.DriverId).ToArray(),
            vehicle.Model);

    public Task<List<DriverResponse>> ListDriversAsync(CancellationToken ct) =>
        db.Drivers.AsNoTracking().OrderBy(x => x.DriverId).Select(ToDriverResponse).ToListAsync(ct);

    public async Task<DriverResponse> GetDriverAsync(int driverId, CancellationToken ct) =>
        await db.Drivers.AsNoTracking().Where(x => x.DriverId == driverId)
            .Select(ToDriverResponse).SingleOrDefaultAsync(ct)
        ?? throw new BusinessException(FleetErrors.DriverNotFound);

    public async Task<DriverResponse> RegisterDriverAsync(DriverRegistrationRequest request, CancellationToken ct)
    {
        var driver = new Driver(request.FullName, request.LicenseNumber);
        db.Drivers.Add(driver);
        await SaveRegistrationAsync(driver, FleetModelConfiguration.DriverLicenseIndex,
            FleetErrors.LicenseAlreadyExists, FleetErrors.DriverNotFound, ct);
        return new DriverResponse(driver.DriverId, driver.FullName, driver.LicenseNumber, [], []);
    }

    public async Task<DriverResponse> UpdateDriverAsync(
        int driverId, DriverRegistrationRequest request, CancellationToken ct)
    {
        var driver = await db.Drivers.FindAsync([driverId], ct)
            ?? throw new BusinessException(FleetErrors.DriverNotFound);
        driver.Update(request.FullName, request.LicenseNumber);
        await SaveRegistrationAsync(driver, FleetModelConfiguration.DriverLicenseIndex,
            FleetErrors.LicenseAlreadyExists, FleetErrors.DriverNotFound, ct);
        return await GetDriverAsync(driverId, ct);
    }

    public async Task DeleteDriverAsync(int driverId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await DispatchEligibility.LockAsync(db, ct);
        if (await db.FleetMissions.AnyAsync(x => x.DriverId == driverId, ct)) throw new BusinessException(FleetErrors.MissionAssignmentInUse);
        if (await db.Drivers.Where(x => x.DriverId == driverId).ExecuteDeleteAsync(ct) == 0)
            throw new BusinessException(FleetErrors.DriverNotFound);
        await transaction.CommitAsync(ct);
    }

    public Task<List<VehicleResponse>> ListVehiclesAsync(CancellationToken ct) =>
        db.Vehicles.AsNoTracking().OrderBy(x => x.VehicleId).Select(ToVehicleResponse).ToListAsync(ct);

    public async Task<VehicleResponse> GetVehicleAsync(int vehicleId, CancellationToken ct) =>
        await db.Vehicles.AsNoTracking().Where(x => x.VehicleId == vehicleId)
            .Select(ToVehicleResponse).SingleOrDefaultAsync(ct)
        ?? throw new BusinessException(FleetErrors.VehicleNotFound);

    public async Task<VehicleResponse> RegisterVehicleAsync(VehicleRegistrationRequest request, CancellationToken ct)
    {
        var vehicle = new Vehicle(request.RegistrationPlate, request.Model);
        db.Vehicles.Add(vehicle);
        await SaveRegistrationAsync(vehicle, FleetModelConfiguration.VehiclePlateIndex,
            FleetErrors.PlateAlreadyExists, FleetErrors.VehicleNotFound, ct);
        return new VehicleResponse(vehicle.VehicleId, vehicle.RegistrationPlate, [], vehicle.Model);
    }

    public async Task<VehicleResponse> UpdateVehicleAsync(
        int vehicleId, VehicleRegistrationRequest request, CancellationToken ct)
    {
        var vehicle = await db.Vehicles.FindAsync([vehicleId], ct)
            ?? throw new BusinessException(FleetErrors.VehicleNotFound);
        vehicle.UpdateRegistration(request.RegistrationPlate, request.Model);
        await SaveRegistrationAsync(vehicle, FleetModelConfiguration.VehiclePlateIndex,
            FleetErrors.PlateAlreadyExists, FleetErrors.VehicleNotFound, ct);
        return await GetVehicleAsync(vehicleId, ct);
    }

    public async Task DeleteVehicleAsync(int vehicleId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await DispatchEligibility.LockAsync(db, ct);
        if (await db.FleetMissions.AnyAsync(x => x.VehicleId == vehicleId, ct)) throw new BusinessException(FleetErrors.MissionAssignmentInUse);
        if (await db.Vehicles.Where(x => x.VehicleId == vehicleId).ExecuteDeleteAsync(ct) == 0)
            throw new BusinessException(FleetErrors.VehicleNotFound);
        await transaction.CommitAsync(ct);
    }

    public async Task AssignVehicleAsync(int driverId, int vehicleId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await LockDriverAsync(driverId, ct))
            throw new BusinessException(FleetErrors.DriverNotFound);

        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO "DriverVehicles" ("DriverId", "VehicleId")
                VALUES ({driverId}, {vehicleId})
                ON CONFLICT ("DriverId", "VehicleId") DO NOTHING
                """, ct);
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.ForeignKeyViolation &&
            error.ConstraintName == FleetModelConfiguration.AssignmentVehicleForeignKey)
        {
            throw new BusinessException(FleetErrors.VehicleNotFound);
        }
        await transaction.CommitAsync(ct);
    }

    public async Task UnassignVehicleAsync(int driverId, int vehicleId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await DispatchEligibility.LockAsync(db, ct);
        if (await LockDriverAsync(driverId, ct))
        {
            if (await db.FleetMissions.AnyAsync(x => x.DriverId == driverId && x.VehicleId == vehicleId, ct))
                throw new BusinessException(FleetErrors.MissionAssignmentInUse);
            await db.DriverVehicles.Where(x => x.DriverId == driverId && x.VehicleId == vehicleId)
                .ExecuteDeleteAsync(ct);
        }
        await transaction.CommitAsync(ct);
    }

    public Task<List<FleetServiceAreaResponse>> ListServiceAreasAsync(CancellationToken ct) =>
        db.ServiceAreas.AsNoTracking().Where(area => !area.IsDeleted)
            .OrderBy(area => area.Name).ThenBy(area => area.ServiceAreaId)
            .Select(area => new FleetServiceAreaResponse(
                area.ServiceAreaId, area.Name, area.Code, area.IsActive, area.DisplayColor))
            .ToListAsync(ct);

    public async Task<DriverResponse> ReplaceAssignmentsAsync(
        int driverId, DriverAssignmentsRequest request, CancellationToken ct)
    {
        if (request.VehicleIds is null || request.ServiceAreaIds is null ||
            request.VehicleIds.Any(id => id <= 0) || request.ServiceAreaIds.Any(id => id <= 0))
        {
            throw new BusinessException(FleetErrors.InvalidAssignments);
        }

        var vehicleIds = request.VehicleIds.Distinct().ToArray();
        var areaIds = request.ServiceAreaIds.Distinct().ToArray();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await DispatchEligibility.LockAsync(db, ct);
        if (!await LockDriverAsync(driverId, ct))
            throw new BusinessException(FleetErrors.DriverNotFound);

        var vehicles = await db.Database.SqlQuery<int>(
            $"""
            SELECT "VehicleId" FROM "Vehicles"
            WHERE "VehicleId" = ANY ({vehicleIds})
            ORDER BY "VehicleId" FOR KEY SHARE
            """).ToListAsync(ct);
        if (vehicles.Count != vehicleIds.Length)
            throw new BusinessException(FleetErrors.VehicleNotFound);

        // Retain existing permissions while an area is inactive. New permissions
        // require an active area, and deleted areas cannot be retained.
        var areas = await db.Database.SqlQuery<int>(
            $"""
            SELECT area."ServiceAreaId" FROM "ServiceAreas" AS area
            WHERE area."ServiceAreaId" = ANY ({areaIds}) AND NOT area."IsDeleted"
                AND (area."IsActive" OR EXISTS (
                    SELECT 1 FROM "DriverServiceAreas" AS assignment
                    WHERE assignment."DriverId" = {driverId}
                        AND assignment."ServiceAreaId" = area."ServiceAreaId"))
            ORDER BY area."ServiceAreaId" FOR SHARE OF area
            """).ToListAsync(ct);
        if (areas.Count != areaIds.Length)
            throw new BusinessException(FleetErrors.ServiceAreaUnavailable);

        if (await db.FleetMissions.AnyAsync(x => x.DriverId == driverId &&
            (!vehicleIds.Contains(x.VehicleId!.Value) || !areaIds.Contains(x.ServiceAreaId!.Value)), ct))
            throw new BusinessException(FleetErrors.MissionAssignmentInUse);
        await db.DriverVehicles.Where(x => x.DriverId == driverId && !vehicleIds.Contains(x.VehicleId))
            .ExecuteDeleteAsync(ct);
        await db.DriverServiceAreas.Where(x => x.DriverId == driverId && !areaIds.Contains(x.ServiceAreaId))
            .ExecuteDeleteAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "DriverVehicles" ("DriverId", "VehicleId")
            SELECT {driverId}, unnest({vehicleIds})
            ON CONFLICT ("DriverId", "VehicleId") DO NOTHING
            """, ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "DriverServiceAreas" ("DriverId", "ServiceAreaId")
            SELECT {driverId}, unnest({areaIds})
            ON CONFLICT ("DriverId", "ServiceAreaId") DO NOTHING
            """, ct);

        var driver = await GetDriverAsync(driverId, ct);
        await transaction.CommitAsync(ct);
        return driver;
    }

    private async Task<bool> LockDriverAsync(int driverId, CancellationToken ct)
    {
        var rows = await db.Database.SqlQuery<int>(
            $"""SELECT "DriverId" FROM "Drivers" WHERE "DriverId" = {driverId} FOR UPDATE""")
            .ToListAsync(ct);
        return rows.Count != 0;
    }

    private async Task SaveRegistrationAsync(
        object registration, string indexName, ErrorDefinition duplicateError, ErrorDefinition missingError,
        CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (
            error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres &&
            postgres.ConstraintName == indexName)
        {
            db.Entry(registration).State = EntityState.Detached;
            throw new BusinessException(duplicateError);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.Entry(registration).State = EntityState.Detached;
            throw new BusinessException(missingError);
        }
    }
}
