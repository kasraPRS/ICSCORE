using System.Text.Json;

namespace UserApi.Core.Models.Fleet;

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
