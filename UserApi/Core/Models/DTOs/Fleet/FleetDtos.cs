using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using UserApi.Core.Domain.Fleet;

namespace UserApi.Core.Models.DTOs.Fleet;

public sealed record DriverRegistrationRequest(
    [Required, StringLength(Driver.MaxNameLength)] string FullName,
    [Required, StringLength(Driver.MaxLicenseNumberLength)] string LicenseNumber);

public sealed record VehicleRegistrationRequest(
    [Required, StringLength(Vehicle.MaxRegistrationPlateLength)] string RegistrationPlate,
    [StringLength(Vehicle.MaxModelLength)] string? Model = null);

public sealed record DriverAssignmentsRequest(
    [Required] int[] VehicleIds,
    [Required] int[] ServiceAreaIds);

public sealed record DriverResponse(
    int DriverId,
    string FullName,
    string LicenseNumber,
    IReadOnlyList<int> VehicleIds,
    IReadOnlyList<int> ServiceAreaIds);

public sealed record VehicleResponse(
    int VehicleId,
    string RegistrationPlate,
    IReadOnlyList<int> DriverIds,
    string? Model);

public sealed record FleetServiceAreaResponse(
    int ServiceAreaId,
    string Name,
    string Code,
    bool IsActive,
    string DisplayColor);

public sealed record MissionSnapshotDto(
    Guid MissionId,
    string MissionName,
    string Status,
    int Revision,
    MissionDriverDto Driver,
    MissionVehicleDto Vehicle,
    MissionServiceAreaDto ServiceArea,
    MissionShiftDto Shift
);

public sealed record MissionDriverDto(
    int DriverId,
    string DriverName,
    string LicenseNumber
);

public sealed record MissionVehicleDto(
    int VehicleId,
    string Plate,
    string? Model
);

public sealed record MissionServiceAreaDto(
    int ServiceAreaId,
    string ServiceAreaName,
    string ServiceAreaCode,
    int GeometryVersion,
    JsonElement ServiceAreaGeoJson
);

public sealed record MissionShiftDto(
    DateTimeOffset ShiftStart,
    DateTimeOffset ShiftEnd
);
