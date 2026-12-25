using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.Interfaces.ServiceAreas;
using UserApi.Services.ServiceAreas;

namespace UserApi.Core.Models.DTOs.Fleet;

public sealed record FleetPublishedAssignmentV1
{
    // Fleet has no independent assignment ID or revision. The published mission pair identifies it.
    public Guid MissionId { get; }
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int MissionRevision { get; }
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int DriverId { get; }
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int VehicleId { get; }
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int ServiceAreaId { get; }
    [JsonConverter(typeof(FleetUtcTimestampConverter))]
    public DateTimeOffset ShiftStart { get; }
    [JsonConverter(typeof(FleetUtcTimestampConverter))]
    public DateTimeOffset ShiftEnd { get; }

    public FleetPublishedAssignmentV1(Guid missionId, int missionRevision, int driverId, int vehicleId,
        int serviceAreaId, DateTimeOffset shiftStart, DateTimeOffset shiftEnd)
    {
        if (missionId == Guid.Empty)
            throw new ArgumentException("A mission ID is required.", nameof(missionId));

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(missionRevision);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(driverId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(vehicleId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(serviceAreaId);
        if (shiftStart == default)
            throw new ArgumentException("A shift start is required.", nameof(shiftStart));
        if (shiftEnd <= shiftStart)
            throw new ArgumentException("Shift end must be after shift start.", nameof(shiftEnd));

        MissionId = missionId;
        MissionRevision = missionRevision;
        DriverId = driverId;
        VehicleId = vehicleId;
        ServiceAreaId = serviceAreaId;
        ShiftStart = shiftStart.ToUniversalTime();
        ShiftEnd = shiftEnd.ToUniversalTime();
    }
}

// Fleet uses service areas for coverage.
public sealed record FleetOperatingAreaV1
{
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int ServiceAreaId { get; }
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int GeometryVersion { get; }
    public string GeoJson { get; }

    // The wire reader accepts the full range of supported publication limits.
    private static readonly IServiceAreaGeometryService WireGeometryService = new ServiceAreaGeometryService(
        Options.Create(new ServiceAreaOptions { MaxPolygonPoints = 100_000, MaxGeoJsonSizeBytes = 10_000_000 }));

    [JsonConstructor]
    private FleetOperatingAreaV1(int serviceAreaId, int geometryVersion, string geoJson)
        : this(serviceAreaId, geometryVersion, geoJson, WireGeometryService)
    {
    }

    private FleetOperatingAreaV1(int serviceAreaId, int geometryVersion, string geoJson,
        IServiceAreaGeometryService geometryService)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(serviceAreaId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(geometryVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(geoJson);
        ArgumentNullException.ThrowIfNull(geometryService);
        geometryService.ParseAndValidateGeoJson(geoJson);

        // Keep the original WGS84 longitude-latitude coordinates, type, rings and precision.
        ServiceAreaId = serviceAreaId;
        GeometryVersion = geometryVersion;
        GeoJson = geoJson;
    }

    // The caller must verify that the supplied GeoJSON belongs to this ServiceArea.GeometryVersion.
    public static FleetOperatingAreaV1 Create(int serviceAreaId, int geometryVersion, string geoJson,
        IServiceAreaGeometryService geometryService) =>
        new(serviceAreaId, geometryVersion, geoJson, geometryService);
}

public sealed record FleetPublishedTaskV1
{
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int OrderId { get; }
    // Fleet assigns a 1-based route position by WindowStart, then OrderId.
    // The position expresses ordering only and carries no execution prerequisites.
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int Sequence { get; }
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int ServiceAreaId { get; }
    [JsonInclude, JsonRequired]
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public double Lat { get; private init; }
    [JsonInclude, JsonRequired]
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public double Lng { get; private init; }
    [JsonConverter(typeof(FleetUtcTimestampConverter))]
    public DateTimeOffset? WindowStart { get; }
    [JsonConverter(typeof(FleetUtcTimestampConverter))]
    public DateTimeOffset? WindowEnd { get; }

    public FleetPublishedTaskV1(int orderId, int sequence, int serviceAreaId, double lat, double lng,
        DateTimeOffset? windowStart = null, DateTimeOffset? windowEnd = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(orderId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sequence);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(serviceAreaId);
        if (!(lat is >= -90 and <= 90))
            throw new ArgumentOutOfRangeException(nameof(lat));
        if (!(lng is >= -180 and <= 180))
            throw new ArgumentOutOfRangeException(nameof(lng));
        if (windowStart.HasValue != windowEnd.HasValue)
            throw new ArgumentException("A delivery window requires both bounds.");
        if (windowStart is { } start && (start == default || windowEnd <= start))
            throw new ArgumentException("A delivery window requires a valid start and a later end.", nameof(windowEnd));

        OrderId = orderId;
        Sequence = sequence;
        ServiceAreaId = serviceAreaId;
        Lat = lat;
        Lng = lng;
        WindowStart = windowStart?.ToUniversalTime();
        WindowEnd = windowEnd?.ToUniversalTime();
    }
}

public sealed record FleetPublishedMissionSnapshotV1
{
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int SchemaVersion { get; }
    public Guid MissionId { get; }
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int Revision { get; }
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int DriverId { get; }
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int VehicleId { get; }
    public FleetPublishedAssignmentV1 Assignment { get; }
    public ImmutableDictionary<int, FleetOperatingAreaV1> Areas { get; }
    public ImmutableList<FleetPublishedTaskV1> Tasks { get; }

    // Supply the verified assignment and geometry revisions for this specific publication.
    public FleetPublishedMissionSnapshotV1(int schemaVersion, Guid missionId, int revision, int driverId, int vehicleId,
        FleetPublishedAssignmentV1 assignment, ImmutableDictionary<int, FleetOperatingAreaV1> areas,
        ImmutableList<FleetPublishedTaskV1> tasks)
    {
        if (schemaVersion != 1)
            throw new ArgumentOutOfRangeException(nameof(schemaVersion));
        ArgumentNullException.ThrowIfNull(assignment);
        ArgumentNullException.ThrowIfNull(areas);
        ArgumentNullException.ThrowIfNull(tasks);
        if (assignment.MissionId != missionId || assignment.MissionRevision != revision ||
            assignment.DriverId != driverId || assignment.VehicleId != vehicleId)
            throw new ArgumentException("The assignment must match the mission, revision, driver and vehicle.", nameof(assignment));

        // Use standard service area ID equality even when the caller supplies a custom comparer.
        areas = areas.WithComparers(EqualityComparer<int>.Default);
        foreach (var (serviceAreaId, area) in areas)
        {
            if (area is null || serviceAreaId != area.ServiceAreaId)
                throw new ArgumentException("Each indexed area must match its service area ID.", nameof(areas));
        }
        if (!areas.ContainsKey(assignment.ServiceAreaId))
            throw new ArgumentException("The assignment must reference an indexed area.", nameof(assignment));

        var orderIds = new HashSet<int>();
        var sequences = new HashSet<int>();
        foreach (var task in tasks)
        {
            if (task is null || !areas.ContainsKey(task.ServiceAreaId))
                throw new ArgumentException("Each task must reference an indexed area.", nameof(tasks));
            if (!orderIds.Add(task.OrderId) || !sequences.Add(task.Sequence))
                throw new ArgumentException("Task order IDs and sequence positions must be unique.", nameof(tasks));
            if (task.WindowStart < assignment.ShiftStart || task.WindowEnd > assignment.ShiftEnd)
                throw new ArgumentException("Task delivery windows must fall within the assigned shift.", nameof(tasks));
        }

        SchemaVersion = schemaVersion;
        MissionId = missionId;
        Revision = revision;
        DriverId = driverId;
        VehicleId = vehicleId;
        Assignment = assignment;
        Areas = areas;
        Tasks = tasks;
    }
}

[JsonConverter(typeof(FleetIntegrationEnumConverter<FleetMissionStatus>))]
public enum FleetMissionStatus
{
    Inactive = 1,
    Active,
    Released,
    Configured
}

[JsonConverter(typeof(FleetIntegrationEnumConverter<FleetExecutionObservationType>))]
public enum FleetExecutionObservationType
{
    MissionAccepted = 1,
    MissionApplied,
    MissionStarted,
    MissionCompleted,
    MissionCancelled,
    TaskVisited,
    TaskCompletionReported,
    VehicleStopped,
    GeofenceViolation,
    TrafficSuspected,
    IncidentSuspected
}

[JsonConverter(typeof(FleetIntegrationEnumConverter<FleetObservationOutcome>))]
public enum FleetObservationOutcome
{
    Accepted = 1,
    Duplicate,
    ConflictingEventId,
    StaleRevision,
    InvalidEvent
}

// Read Fleet's authoritative lifecycle status for a published revision.
public sealed record FleetMissionStatusV1
{
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int SchemaVersion { get; }
    public Guid MissionId { get; }
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int Revision { get; }
    public FleetMissionStatus Status { get; }

    public FleetMissionStatusV1(int schemaVersion, Guid missionId, int revision, FleetMissionStatus status)
    {
        if (schemaVersion != 1)
            throw new ArgumentOutOfRangeException(nameof(schemaVersion));
        if (missionId == Guid.Empty)
            throw new ArgumentException("A mission ID is required.", nameof(missionId));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(revision);
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status));

        SchemaVersion = schemaVersion;
        MissionId = missionId;
        Revision = revision;
        Status = status;
    }
}

// Every operation requires trusted external ownership context that authorizes the mission,
// revision, task and actor references. Fleet has no tenant ID. Never derive ownership from
// this payload, including its mission, actor or correlation values.
// Applied acknowledges a publication. A task visit, completion report, mission status report
// or suspicion represents a reported observation. ICScore decides any business transition.
public sealed record FleetExecutionObservationV1
{
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int SchemaVersion { get; }
    public Guid EventId { get; }
    public FleetExecutionObservationType EventType { get; }
    public Guid MissionId { get; }
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int Revision { get; }
    // Fleet uses CustomerOrderId as the task identity within the mission revision.
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int? TaskId { get; }
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int? DriverId { get; }
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int? VehicleId { get; }
    [JsonConverter(typeof(FleetUtcTimestampConverter))]
    public DateTimeOffset OccurredAtUtc { get; }
    public string CorrelationId { get; }

    public FleetExecutionObservationV1(int schemaVersion, Guid eventId, FleetExecutionObservationType eventType,
        Guid missionId, int revision, int? taskId, int? driverId, int? vehicleId, DateTimeOffset occurredAtUtc,
        string correlationId)
    {
        if (schemaVersion != 1)
            throw new ArgumentOutOfRangeException(nameof(schemaVersion));
        if (eventId == Guid.Empty)
            throw new ArgumentException("An event ID is required.", nameof(eventId));
        if (!Enum.IsDefined(eventType))
            throw new ArgumentOutOfRangeException(nameof(eventType));
        if (missionId == Guid.Empty)
            throw new ArgumentException("A mission ID is required.", nameof(missionId));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(revision);
        bool isTaskObservation = eventType is FleetExecutionObservationType.TaskVisited
            or FleetExecutionObservationType.TaskCompletionReported;
        if (taskId is <= 0 || taskId.HasValue != isTaskObservation)
            throw new ArgumentException("Task ID must match the observation scope.", nameof(taskId));
        if (driverId is <= 0 || vehicleId is <= 0 || (driverId is null && vehicleId is null))
            throw new ArgumentException("Supply a positive driver or vehicle ID.");
        if (occurredAtUtc == default || occurredAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("A UTC occurrence is required.", nameof(occurredAtUtc));
        if (string.IsNullOrWhiteSpace(correlationId) || correlationId.Length > 160)
            throw new ArgumentException("Supply a correlation value of up to 160 characters.", nameof(correlationId));

        SchemaVersion = schemaVersion;
        EventId = eventId;
        EventType = eventType;
        MissionId = missionId;
        Revision = revision;
        TaskId = taskId;
        DriverId = driverId;
        VehicleId = vehicleId;
        OccurredAtUtc = occurredAtUtc;
        CorrelationId = correlationId;
    }
}

// Within authorized ownership scope, the same event ID and payload are a duplicate.
// A different payload under that ID conflicts. Check known IDs before processing an
// unseen event, whose revision must still be current. Stale events have no effect.
// Accepted acknowledges receipt only. Correlation does not participate in event identity.
// InvalidEvent is available when an identifiable event fails validation. An invalid
// envelope without a usable event ID fails validation before any event receipt is created.
public sealed record FleetObservationResponseV1
{
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int SchemaVersion { get; }
    public Guid EventId { get; }
    public FleetObservationOutcome Outcome { get; }

    public FleetObservationResponseV1(int schemaVersion, Guid eventId, FleetObservationOutcome outcome)
    {
        if (schemaVersion != 1)
            throw new ArgumentOutOfRangeException(nameof(schemaVersion));
        if (eventId == Guid.Empty)
            throw new ArgumentException("An event ID is required.", nameof(eventId));
        if (!Enum.IsDefined(outcome))
            throw new ArgumentOutOfRangeException(nameof(outcome));

        SchemaVersion = schemaVersion;
        EventId = eventId;
        Outcome = outcome;
    }
}

// The declared names are v1 wire values. Require exact spelling and string tokens.
internal sealed class FleetIntegrationEnumConverter<T> : JsonConverter<T> where T : struct, Enum
{
    private static readonly Dictionary<string, T> WireValues = Enum.GetValues<T>()
        .ToDictionary(value => value.ToString(), StringComparer.Ordinal);

    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String && WireValues.TryGetValue(reader.GetString()!, out var value))
            return value;
        throw new JsonException("Unsupported Fleet contract value.");
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
    {
        var name = Enum.GetName(value) ?? throw new JsonException("Unsupported Fleet contract value.");
        writer.WriteStringValue(name);
    }
}

internal sealed class FleetUtcTimestampConverter : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var timestamp = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
        if (timestamp is not null &&
            (timestamp.EndsWith('Z') || timestamp.EndsWith("+00:00", StringComparison.Ordinal)) &&
            reader.TryGetDateTimeOffset(out var value))
            return value;
        throw new JsonException("Fleet integration timestamps must specify UTC.");
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
