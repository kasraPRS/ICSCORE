namespace UserApi.Core.Models.Kivo;

public sealed class KivoUnit
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string KeyHash { get; set; } = "";
    public string Lifecycle { get; set; } = "Registered";
    public int ConfigurationVersion { get; set; }
    public int AppliedConfigurationVersion { get; set; }
    public int? DriverId { get; set; }
    public int? VehicleId { get; set; }
    public int? ServiceAreaId { get; set; }
    public DateTimeOffset? ShiftStart { get; set; }
    public DateTimeOffset? ShiftEnd { get; set; }
    public DateTimeOffset? PairedAt { get; set; }
    public int Revision { get; set; }
    public DateTimeOffset? LastContactAt { get; set; }
    public DateTimeOffset? LastFixAt { get; set; }
    public int LastFixRevision { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? SpeedKph { get; set; }
    public DateTimeOffset? StoppedSince { get; set; }
    public bool? Inside { get; set; }
    public int AppliedRevision { get; set; }
    public int PendingEvents { get; set; }
    public int FenceVersion { get; set; }
    public string FenceFingerprint { get; set; } = "";
    public int AppliedFenceVersion { get; set; }
    public string? FenceReportJson { get; set; }
    public DateTimeOffset? FenceEligibleAt { get; set; }
}

public sealed class KivoPlan
{
    public Guid UnitId { get; set; }
    public int Revision { get; set; }
    public KivoUnit Unit { get; set; } = null!;
    public int DriverId { get; set; }
    public int VehicleId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public double StartLat { get; set; }
    public double StartLng { get; set; }
    public string CostMode { get; set; } = "";
    public double EstimatedCost { get; set; }
    public string AreasJson { get; set; } = "";
    public DateTimeOffset? LastObservedAt { get; set; }
    public DateTimeOffset? OutsideSince { get; set; }
    public List<KivoStop> Stops { get; set; } = [];
}

public sealed class KivoStop
{
    public bool IsCurrent { get; set; }
    public DateTimeOffset? WindowStart { get; set; }
    public DateTimeOffset? WindowEnd { get; set; }
    public Guid UnitId { get; set; }
    public int Revision { get; set; }
    public KivoPlan Plan { get; set; } = null!;
    public int OrderId { get; set; }
    public int Sequence { get; set; }
    public int ServiceAreaId { get; set; }
    public double Lat { get; set; }
    public double Lng { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public sealed class KivoEvent
{
    public long Id { get; set; }
    public Guid UnitId { get; set; }
    public string Boot { get; set; } = "";
    public long Sequence { get; set; }
    public int Revision { get; set; }
    public DateTimeOffset At { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public double? Lat { get; set; }
    public double? Lng { get; set; }
    public double? SpeedKph { get; set; }
    public int? StoppedSeconds { get; set; }
    public bool? Inside { get; set; }
    public int? CompletedOrderId { get; set; }
    public string? FenceTransitionJson { get; set; }
}

public sealed class KivoAlert
{
    public long Id { get; set; }
    public Guid UnitId { get; set; }
    public int Revision { get; set; }
    public DateTimeOffset OutsideSince { get; set; }
    public DateTimeOffset ReportedAt { get; set; }
    public DateTimeOffset? ReturnedAt { get; set; }
    public DateTimeOffset? AcknowledgedAt { get; set; }
    public double Lat { get; set; }
    public double Lng { get; set; }
}


// Immutable snapshots preserve assignment and lifecycle history without storing keys.
public sealed class KivoLifecycleEvent
{
    public long Id { get; set; }
    public Guid UnitId { get; set; }
    public DateTimeOffset At { get; set; }
    public string Lifecycle { get; set; } = "";
    public string Action { get; set; } = "";
    public int ConfigurationVersion { get; set; }
    public int? DriverId { get; set; }
    public int? VehicleId { get; set; }
    public int? ServiceAreaId { get; set; }
    public DateTimeOffset? ShiftStart { get; set; }
    public DateTimeOffset? ShiftEnd { get; set; }
}
