using System;

public sealed record OperationalAssignmentReady
(
    Guid AssignmentId,
    int AssignmentVersion,
    Guid EventId,
    string EventType,
    int EventVersion,
    Guid MissionId,
    int? DriverId,
    int? VehicleId,
    int? ServiceAreaId,
    DateTimeOffset ShiftStart,
    DateTimeOffset ShiftEnd
);