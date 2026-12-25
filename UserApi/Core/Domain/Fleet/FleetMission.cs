using UserApi.Core.Models.ServiceAreas;

namespace UserApi.Core.Domain.Fleet;

public sealed class FleetMission
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Status { get; set; } = "Released";
    public int Revision { get; set; }
    public int? DriverId { get; set; }
    public Driver? Driver { get; set; }
    public int? VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }
    public int? ServiceAreaId { get; set; }
    public ServiceArea? ServiceArea { get; set; }
    public Guid? ShiftId { get; set; }
    public DateTimeOffset? ShiftStart { get; set; }
    public DateTimeOffset? ShiftEnd { get; set; }
    public Guid? PlanId { get; set; }
    public long EventVersion { get; set; }
}

public sealed class FleetMissionEvent
{
    public long Id { get; set; }
    public Guid MissionId { get; set; }
    public DateTimeOffset At { get; set; }
    public string Status { get; set; } = "";
    public string Action { get; set; } = "";
    public int? DriverId { get; set; }
    public int? VehicleId { get; set; }
    public int? ServiceAreaId { get; set; }
    public DateTimeOffset? ShiftStart { get; set; }
    public DateTimeOffset? ShiftEnd { get; set; }
}

public sealed class FleetMissionPlan
{
    public Guid MissionId { get; set; }
    public int Revision { get; set; }
    public int DriverId { get; set; }
    public int VehicleId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public double StartLat { get; set; }
    public double StartLng { get; set; }
    public string CostMode { get; set; } = "schedule";
    public double EstimatedCost { get; set; }
    public string AreasJson { get; set; } = "[]";
    public List<FleetMissionStop> Stops { get; set; } = [];
}

public sealed class FleetMissionStop
{
    public Guid MissionId { get; set; }
    public int Revision { get; set; }
    public int OrderId { get; set; }
    public int Sequence { get; set; }
    public int ServiceAreaId { get; set; }
    public double Lat { get; set; }
    public double Lng { get; set; }
    public DateTimeOffset? WindowStart { get; set; }
    public DateTimeOffset? WindowEnd { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public bool IsCurrent { get; set; }
}
