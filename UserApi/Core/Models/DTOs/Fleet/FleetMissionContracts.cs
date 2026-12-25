using System.ComponentModel.DataAnnotations;

namespace UserApi.Core.Models.DTOs.Fleet;

public sealed record FleetMissionCreateRequest([Required, StringLength(100)] string Name, [Required] FleetMissionAssignment Assignment);
public sealed record FleetMissionAssignment(int DriverId, int VehicleId, int ServiceAreaId,
    DateTimeOffset ShiftStart, DateTimeOffset ShiftEnd);
public sealed record FleetMissionResponse(Guid Id, string Name, string Status, int Revision,
    FleetMissionAssignment? Assignment);
public sealed record FleetPublishPlanRequest(double StartLat, double StartLng, [Required] int[] OrderIds);
public sealed record FleetReplanRequest(double? StartLat, double? StartLng);
public sealed record FleetCompleteStopRequest(DateTimeOffset? CompletedAt);
public sealed record FleetCandidate(int OrderId, int ServiceAreaId, string AreaName, double Lat, double Lng,
    DateTimeOffset? WindowStart = null, DateTimeOffset? WindowEnd = null);
public sealed record FleetAllocation(int OrderId, string? PendingReason);
public sealed record FleetAreaSnapshot(int ServiceAreaId, string Name, double[][][][] Polygons);
public sealed record FleetMissionPlanSummary(int Revision, int DriverId, int VehicleId, DateTimeOffset CreatedAt, int StopCount);
public sealed record FleetMissionPlanResponse(Guid MissionId, int Revision, int DriverId, int VehicleId,
    DateTimeOffset CreatedAt, double StartLat, double StartLng, string CostMode, double EstimatedCost,
    FleetAreaSnapshot[] Areas, FleetMissionStopResponse[] Stops);
public sealed record FleetMissionStopResponse(int OrderId, int Sequence, int ServiceAreaId, double Lat, double Lng,
    DateTimeOffset? WindowStart, DateTimeOffset? WindowEnd, DateTimeOffset? CompletedAt, bool IsCurrent);
public sealed record FleetMissionEventResponse(long Id, DateTimeOffset At, string Status, string Action,
    FleetMissionAssignment? Assignment);
