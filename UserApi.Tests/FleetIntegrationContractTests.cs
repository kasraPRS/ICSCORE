using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace UserApi.Tests;

public sealed class FleetIntegrationContractTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly Guid MissionId = Guid.Parse("0137e465-99ba-4504-abda-bf87919611ca");
    private static readonly Guid EventId = Guid.Parse("d55b70a7-46c7-4210-a706-335eaa9f3030");
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-06-10T08:30:00Z");
    private const string Rings = "[[[51.123456789,35.2],[52,35.2],[52,36],[51.123456789,36],[51.123456789,35.2]],[[51.3,35.3],[51.5,35.3],[51.5,35.5],[51.3,35.5],[51.3,35.3]]]";
    private const string SecondPolygon = "[[[53,35],[54,35],[54,36],[53,36],[53,35]]]";

    private static FleetExecutionObservationV1 Observation =>
        new(1, EventId, FleetExecutionObservationType.TaskVisited, MissionId, 2, 42, 7, null, Start, "opaque");

    [Fact]
    public void EventContractsRoundTripWithWebDefaults()
    {
        var status = new FleetMissionStatusV1(1, MissionId, 2, FleetMissionStatus.Active);
        var response = new FleetObservationResponseV1(1, EventId, FleetObservationOutcome.Accepted);
        Assert.Equal(status, Read<FleetMissionStatusV1>(Write(status)));
        Assert.Equal(response, Read<FleetObservationResponseV1>(Write(response)));
        Assert.Equal("Active", Write(status)["status"]!.GetValue<string>());
        Assert.Equal("Accepted", Write(response)["outcome"]!.GetValue<string>());

        var wire = Write(Observation);
        Assert.Equal("TaskVisited", wire["eventType"]!.GetValue<string>());
        Assert.Equal(EventId.ToString(), wire["eventId"]!.GetValue<string>());
        Assert.Equal(MissionId.ToString(), wire["missionId"]!.GetValue<string>());
        Assert.Equal(1, wire["schemaVersion"]!.GetValue<int>());
        Assert.EndsWith("+00:00", wire["occurredAtUtc"]!.GetValue<string>());
        wire["occurredAtUtc"] = "2026-06-10T08:30:00Z";
        wire["futureField"] = new JsonObject { ["optional"] = true };
        wire["tenantId"] = "untrusted";
        var decoded = Read<FleetExecutionObservationV1>(wire);
        Assert.Equal(Observation, decoded);
        Assert.Equal(TimeSpan.Zero, decoded.OccurredAtUtc.Offset);
        Assert.False(Write(decoded).ContainsKey("tenantId"));
    }

    [Fact]
    public void RequiredEventDataMustBePresentAndValid()
    {
        RejectMissing(Observation, "schemaVersion", "eventId", "eventType", "missionId", "revision",
            "taskId", "driverId", "occurredAtUtc", "correlationId");
        RejectMissing(new FleetMissionStatusV1(1, MissionId, 2, FleetMissionStatus.Active),
            "schemaVersion", "missionId", "revision", "status");
        RejectMissing(new FleetObservationResponseV1(1, EventId, FleetObservationOutcome.Accepted),
            "schemaVersion", "eventId", "outcome");

        foreach (var (field, invalid) in new (string, object?)[]
        {
            ("schemaVersion", 2), ("schemaVersion", "1"), ("eventId", Guid.Empty),
            ("missionId", "invalid"), ("revision", 0), ("eventType", 2), ("eventType", "taskVisited"),
            ("eventType", "Unknown"), ("taskId", 0), ("driverId", null), ("correlationId", " "),
            ("occurredAtUtc", "2026-06-10T12:00:00+03:30"), ("occurredAtUtc", "2026-06-10T08:30:00")
        })
        {
            var wire = Write(Observation);
            wire[field] = JsonSerializer.SerializeToNode(invalid, Web);
            Reject<FleetExecutionObservationV1>(wire);
        }
    }

    [Theory]
    [InlineData(FleetExecutionObservationType.MissionAccepted, null)]
    [InlineData(FleetExecutionObservationType.MissionApplied, null)]
    [InlineData(FleetExecutionObservationType.MissionStarted, null)]
    [InlineData(FleetExecutionObservationType.MissionCompleted, null)]
    [InlineData(FleetExecutionObservationType.MissionCancelled, null)]
    [InlineData(FleetExecutionObservationType.TaskVisited, 42)]
    [InlineData(FleetExecutionObservationType.TaskCompletionReported, 42)]
    [InlineData(FleetExecutionObservationType.VehicleStopped, null)]
    [InlineData(FleetExecutionObservationType.GeofenceViolation, null)]
    [InlineData(FleetExecutionObservationType.TrafficSuspected, null)]
    [InlineData(FleetExecutionObservationType.IncidentSuspected, null)]
    public void ObservationsHaveDistinctWireNamesAndRequireTheCorrectTaskScope(
        FleetExecutionObservationType eventType, int? taskId)
    {
        var observation = new FleetExecutionObservationV1(1, EventId, eventType, MissionId, 2,
            taskId, null, 8, Start, "opaque");
        var wire = Write(observation);
        Assert.Equal(eventType.ToString(), wire["eventType"]!.GetValue<string>());
        Assert.Equal(observation, Read<FleetExecutionObservationV1>(wire));
        wire["taskId"] = taskId.HasValue ? null : JsonValue.Create(42);
        Reject<FleetExecutionObservationV1>(wire);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissionRoundTripPreservesImmutableCollectionsAndGeometry(bool multiPolygon)
    {
        var geoJson = multiPolygon
            ? $$"""{"type":"MultiPolygon","coordinates":[{{Rings}},{{SecondPolygon}}]}"""
            : $$"""{"type":"Polygon","coordinates":{{Rings}}}""";
        var geometryService = new ServiceAreaGeometryService(Options.Create(new ServiceAreaOptions()));
        var assignment = new FleetPublishedAssignmentV1(MissionId, 2, 7, 8, 3, Start, Start.AddHours(2));
        var area = FleetOperatingAreaV1.Create(3, 4, geoJson, geometryService);
        var zone = TimeSpan.FromMinutes(210);
        var task = new FleetPublishedTaskV1(42, 1, 3, 0, 0, Start.ToOffset(zone), Start.AddHours(1).ToOffset(zone));
        var areas = ImmutableDictionary.CreateBuilder<int, FleetOperatingAreaV1>();
        areas.Add(3, area);
        var tasks = ImmutableList.CreateBuilder<FleetPublishedTaskV1>();
        tasks.Add(task);
        var snapshot = new FleetPublishedMissionSnapshotV1(1, MissionId, 2, 7, 8, assignment, areas.ToImmutable(), tasks.ToImmutable());
        areas.Clear();
        tasks.Clear();

        var wire = Write(snapshot);
        wire["futureField"] = true;
        var decoded = Read<FleetPublishedMissionSnapshotV1>(wire);
        Assert.Equal(1, decoded.SchemaVersion);
        Assert.Equal(MissionId, decoded.MissionId);
        Assert.Equal(assignment, decoded.Assignment);
        Assert.Equal(task, Assert.Single(decoded.Tasks));
        Assert.Equal(TimeSpan.Zero, decoded.Tasks[0].WindowStart!.Value.Offset);
        Assert.Empty(decoded.Tasks.Clear());
        Assert.Empty(decoded.Areas.Remove(3));
        Assert.Equal(area, Assert.Single(decoded.Areas).Value);
        Assert.Single(decoded.Tasks);
        Assert.Equal(geoJson, decoded.Areas[3].GeoJson);

        var geometry = geometryService.ParseAndValidateGeoJson(decoded.Areas[3].GeoJson);
        Assert.Equal(4326, geometry.SRID);
        var polygon = multiPolygon
            ? Assert.IsType<Polygon>(Assert.IsType<MultiPolygon>(geometry).GetGeometryN(0))
            : Assert.IsType<Polygon>(geometry);
        Assert.Equal(multiPolygon ? 2 : 1, geometry.NumGeometries);
        Assert.Equal(1, polygon.NumInteriorRings);
        Assert.Equal((51.123456789, 35.2), (polygon.Coordinate.X, polygon.Coordinate.Y));
        var hole = polygon.GetInteriorRingN(0).Coordinate;
        Assert.Equal((51.3, 35.3), (hole.X, hole.Y));

        RejectMissing(assignment, "missionId", "missionRevision", "driverId", "vehicleId", "serviceAreaId",
            "shiftStart", "shiftEnd");
        var invalidAssignment = Write(assignment);
        invalidAssignment["shiftStart"] = "2026-06-10T08:30:00";
        Reject<FleetPublishedAssignmentV1>(invalidAssignment);
        RejectMissing(task, "orderId", "sequence", "serviceAreaId", "lat", "lng");
        var invalidTask = Write(task);
        invalidTask["lat"] = 91;
        Reject<FleetPublishedTaskV1>(invalidTask);
        invalidTask["lat"] = "0";
        Reject<FleetPublishedTaskV1>(invalidTask);
        RejectMissing(area, "serviceAreaId", "geometryVersion", "geoJson");
        var invalidArea = Write(area);
        invalidArea["geoJson"] = """{"type":"Point","coordinates":[51.3,35.3]}""";
        Assert.Throws<BusinessException>(() => Read<FleetOperatingAreaV1>(invalidArea));
        RejectMissing(snapshot, "schemaVersion", "missionId", "revision", "driverId", "vehicleId", "assignment", "areas", "tasks");
        wire["schemaVersion"] = 2;
        Reject<FleetPublishedMissionSnapshotV1>(wire);
    }

    private static JsonObject Write<T>(T value) => JsonSerializer.SerializeToNode(value, Web)!.AsObject();

    private static T Read<T>(JsonObject wire) => wire.Deserialize<T>(Web)!;

    private static void RejectMissing<T>(T value, params string[] fields)
    {
        foreach (var field in fields)
        {
            var wire = Write(value);
            Assert.True(wire.Remove(field));
            Reject<T>(wire);
        }
    }

    private static void Reject<T>(JsonObject wire)
    {
        var error = Record.Exception(() => Read<T>(wire));
        Assert.True(error is JsonException or ArgumentException, $"Unexpected result for {wire}: {error}");
    }
}
