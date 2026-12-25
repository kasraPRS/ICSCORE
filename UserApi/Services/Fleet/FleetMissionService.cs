using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Domain.Fleet;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Models.DTOs.Fleet;
using UserApi.Core.Models.ServiceAreas;
using UserApi.Data;
using UserApi.Core.Interfaces.Outbox;

namespace UserApi.Services.Fleet;

public sealed class FleetMissionService(
    ApiDbContext db,
    IOutboxWriter outbox,
    FleetSnapshotService snapshotService)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly DispatchEligibility eligibility = new(db);

    public async Task<List<FleetMissionResponse>> ListAsync(CancellationToken ct) =>
        (await db.FleetMissions.AsNoTracking().OrderBy(x => x.Name).ThenBy(x => x.Id).ToListAsync(ct))
        .Select(ToResponse).ToList();

    public async Task<FleetMissionResponse> GetAsync(Guid id, CancellationToken ct) =>
        ToResponse(await FindAsync(id, ct));

    public async Task<FleetMissionResponse> CreateAsync(FleetMissionCreateRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 100 || request.Name.Contains('\0'))
            throw Error("INVALID_NAME", "Enter a mission name of up to 100 characters.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await DispatchEligibility.LockAsync(db, ct);
        var mission = new FleetMission { Id = Guid.NewGuid(), Name = request.Name.Trim() };
        await ConfigureAsync(mission, request.Assignment, ct);
        db.FleetMissions.Add(mission);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToResponse(mission);
    }

    public Task<FleetMissionResponse> AssignAsync(Guid id, FleetMissionAssignment assignment, CancellationToken ct) =>
        ChangeAsync(id, mission => ConfigureAsync(mission, assignment, ct), ct);

    public Task<FleetMissionResponse> SetActiveAsync(Guid id, bool active, CancellationToken ct) =>
        ChangeAsync(id, async mission =>
        {
            if (active)
            {
                if (mission.Status == "Active") return;
                await RequireAssignmentAsync(mission, ct);
                mission.Status = "Active";
                Record(mission, "Activate");
                var eventVersion = checked((int)(mission.EventVersion + 1));
                mission.EventVersion = eventVersion;
                var snapshot = await snapshotService.CreateAsync(mission, ct);
                await outbox.EnqueueMissionAssignmentAsync(snapshot, eventVersion, correlationId: null, ct: ct);
            }
            else if (mission.Status == "Active")
            {
                await RetireAsync(mission, ct);
                mission.Status = "Inactive";
                Record(mission, "Deactivate");
            }
        }, ct);

    public Task<FleetMissionResponse> ReleaseAsync(Guid id, CancellationToken ct) =>
        ChangeAsync(id, async mission =>
        {
            if (mission.Status == "Released") return;
            RequireInactive(mission);
            await RetireAsync(mission, ct);
            Record(mission, "Release", "Released");
            mission.Status = "Released";
            mission.DriverId = null;
            mission.VehicleId = null;
            mission.ServiceAreaId = null;
            mission.ShiftStart = null;
            mission.ShiftEnd = null;
        }, ct);

    public async Task<List<FleetMissionEventResponse>> HistoryAsync(Guid id, CancellationToken ct)
    {
        await FindAsync(id, ct);
        var events = await db.FleetMissionEvents.AsNoTracking().Where(x => x.MissionId == id)
            .OrderByDescending(x => x.At).ThenByDescending(x => x.Id).ToListAsync(ct);
        return events.Select(x => new FleetMissionEventResponse(x.Id, x.At, x.Status, x.Action,
            Assignment(x.DriverId, x.VehicleId, x.ServiceAreaId, x.ShiftStart, x.ShiftEnd))).ToList();
    }

    public async Task<List<FleetMissionPlanSummary>> PlansAsync(Guid id, CancellationToken ct)
    {
        await FindAsync(id, ct);
        return await db.FleetMissionPlans.AsNoTracking().Where(x => x.MissionId == id).OrderByDescending(x => x.Revision)
            .Select(x => new FleetMissionPlanSummary(x.Revision, x.DriverId, x.VehicleId, x.CreatedAt, x.Stops.Count))
            .ToListAsync(ct);
    }

    public async Task<FleetMissionPlanResponse?> GetPlanAsync(Guid id, int? revision, CancellationToken ct)
    {
        var mission = await FindAsync(id, ct);
        var plan = await FindPlanAsync(id, revision ?? mission.Revision, ct);
        if (plan is null && revision.HasValue)
            throw Error("PLAN_NOT_FOUND", "This mission revision was not found.");
        return plan is null ? null : ToResponse(plan);
    }

    public async Task<List<FleetCandidate>> CandidatesAsync(Guid id, CancellationToken ct)
    {
        var mission = await FindAsync(id, ct);
        RequireActive(mission);
        var (assignment, areas) = await RequireAssignmentAsync(mission, ct);
        return (await FindCandidatesAsync(mission.Id, assignment, areas, null, ct))
            .OrderByDescending(x => x.OrderId).Take(200).ToList();
    }

    public async Task<List<FleetAllocation>> AllocationsAsync(Guid id, CancellationToken ct)
    {
        var mission = await FindAsync(id, ct);
        var rows = await db.CustomerOrders.AsNoTracking().OrderByDescending(x => x.CustomerOrderId).Take(200)
            .Select(x => new { x.CustomerOrderId, x.PaymentStatus, x.Latitude, x.Longitude }).ToListAsync(ct);
        if (mission.Status != "Active" || mission.ShiftEnd <= DateTimeOffset.UtcNow)
            return rows.Select(x => new FleetAllocation(x.CustomerOrderId, "FLEET_SETUP_REQUIRED")).ToList();

        var assignment = ToResponse(mission).Assignment!;
        var areas = await AreasAsync(assignment, ct);
        if (!areas.Any(x => x.ServiceAreaId == assignment.ServiceAreaId))
            return rows.Select(x => new FleetAllocation(x.CustomerOrderId, "FLEET_SETUP_REQUIRED")).ToList();

        var ids = rows.Select(x => x.CustomerOrderId).ToArray();
        var eligible = (await FindCandidatesAsync(id, assignment, areas, ids, ct)).Select(x => x.OrderId).ToHashSet();
        var inside = (await eligibility.SpatialOrders(assignment.DriverId, assignment.ShiftStart, assignment.ShiftEnd)
            .Where(x => ids.Contains(x.CustomerOrderId)).Select(x => x.CustomerOrderId).ToListAsync(ct)).ToHashSet();
        var available = (await eligibility.AvailableOrders(id).Where(x => ids.Contains(x.CustomerOrderId))
            .Select(x => x.CustomerOrderId).ToListAsync(ct)).ToHashSet();
        return rows.Select(x => new FleetAllocation(x.CustomerOrderId,
            eligible.Contains(x.CustomerOrderId) ? null :
            x.PaymentStatus != "Paid" ? "PAYMENT_REQUIRED" :
            x.Latitude is null || x.Longitude is null ? "LOCATION_REQUIRED" :
            !available.Contains(x.CustomerOrderId) ? "DISPATCH_UNAVAILABLE" :
            !inside.Contains(x.CustomerOrderId) ? "OUTSIDE_SERVICE_AREA" : "DELIVERY_WINDOW_MISMATCH")).ToList();
    }

    public Task<FleetMissionPlanResponse> PublishAsync(Guid id, FleetPublishPlanRequest request, CancellationToken ct) =>
        PlanAsync(id, request, null, ct);

    public Task<FleetMissionPlanResponse> ReplanAsync(Guid id, FleetReplanRequest? origin, CancellationToken ct) =>
        PlanAsync(id, null, origin, ct);

    public async Task<FleetMissionStopResponse> CompleteAsync(Guid id, int revision, int orderId,
        FleetCompleteStopRequest? request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await DispatchEligibility.LockAsync(db, ct);
        var mission = await FindAsync(id, ct);
        var now = DateTimeOffset.UtcNow;
        var at = request?.CompletedAt?.ToUniversalTime() ?? now;
        if (at > now) throw Error("INVALID_COMPLETION", "Completion time must be at or before the current time.");

        var stops = await db.FleetMissionStops.Where(x => x.MissionId == id && x.OrderId == orderId)
            .OrderBy(x => x.Revision).ToListAsync(ct);
        var index = stops.FindIndex(x => x.Revision == revision);
        if (index < 0) throw Error("STOP_NOT_FOUND", "This order was not on the requested mission revision.");

        var origin = stops[index];
        // Consecutive revisions carrying the order belong to the same allocation.
        // Retirement and removing an order from a route break that sequence.
        var first = index;
        while (first > 0 && stops[first - 1].Revision == stops[first].Revision - 1) first--;
        var last = index;
        while (last + 1 < stops.Count && stops[last + 1].Revision == stops[last].Revision + 1) last++;
        var allocation = stops.GetRange(first, last - first + 1);
        var previous = allocation.Min(x => x.CompletedAt);
        if (previous is null &&
            (mission.Status != "Active" || !allocation.Any(x => x.IsCurrent && x.Revision == mission.Revision) ||
             !await eligibility.PaidOrders().AnyAsync(x => x.CustomerOrderId == orderId, ct)))
            throw Error("STOP_UNAVAILABLE", "The order has no eligible current allocation on this mission.");

        // Match PostgreSQL timestamp precision before returning the value to the caller.
        at = at.AddTicks(-(at.Ticks % 10));
        var completedAt = previous < at ? previous : at;
        foreach (var stop in allocation)
            stop.CompletedAt = completedAt;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToResponse(origin);
    }

    private async Task<FleetMissionPlanResponse> PlanAsync(Guid id, FleetPublishPlanRequest? request,
        FleetReplanRequest? origin, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await DispatchEligibility.LockAsync(db, ct);
        var mission = await FindAsync(id, ct, track: true);
        RequireActive(mission);
        var (assignment, areas) = await RequireAssignmentAsync(mission, ct);
        var replan = request is null;
        if (request is null)
        {
            if (origin?.StartLat.HasValue != origin?.StartLng.HasValue)
                throw Error("INVALID_PLAN", "Supply both start coordinates.");
            var previous = await FindPlanAsync(id, mission.Revision, ct)
                ?? throw Error("PLAN_NOT_FOUND", "Publish a route before replanning.");
            request = new FleetPublishPlanRequest(origin?.StartLat ?? previous.StartLat, origin?.StartLng ?? previous.StartLng,
                previous.Stops.Where(x => x.IsCurrent && x.CompletedAt is null).Select(x => x.OrderId).ToArray());
        }

        if (!DispatchEligibility.ValidPoint(request.StartLat, request.StartLng) || request.OrderIds is null ||
            request.OrderIds.Any(x => x <= 0) || request.OrderIds.Length != request.OrderIds.Distinct().Count())
            throw Error("INVALID_PLAN", "Enter valid start coordinates and distinct order IDs.");

        var candidates = await FindCandidatesAsync(id, assignment, areas, request.OrderIds, ct);
        if (!replan && candidates.Count != request.OrderIds.Length)
            throw Error("ORDER_UNAVAILABLE", "Refresh candidates. At least one order cannot be allocated to this mission.");

        var plan = NewPlan(mission, assignment.DriverId, assignment.VehicleId, request.StartLat, request.StartLng,
            JsonSerializer.Serialize(areas.Select(DispatchEligibility.EncodeArea), Json));
        plan.Stops = DispatchEligibility.Route(candidates).Select((stop, index) => new FleetMissionStop
        {
            MissionId = id,
            Revision = plan.Revision,
            OrderId = stop.OrderId,
            Sequence = index + 1,
            ServiceAreaId = stop.ServiceAreaId,
            Lat = stop.Lat,
            Lng = stop.Lng,
            WindowStart = stop.WindowStart,
            WindowEnd = stop.WindowEnd,
            IsCurrent = true
        }).ToList();

        await ClearCurrentAsync(id, ct);
        db.FleetMissionPlans.Add(plan);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToResponse(plan);
    }

    private async Task<FleetMissionResponse> ChangeAsync(Guid id, Func<FleetMission, Task> change, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await DispatchEligibility.LockAsync(db, ct);
        var mission = await FindAsync(id, ct, track: true);
        await change(mission);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToResponse(mission);
    }

    private async Task ConfigureAsync(FleetMission mission, FleetMissionAssignment assignment, CancellationToken ct)
    {
        RequireInactive(mission);
        assignment = assignment with { ShiftStart = assignment.ShiftStart.ToUniversalTime(), ShiftEnd = assignment.ShiftEnd.ToUniversalTime() };
        if (assignment.ShiftEnd <= assignment.ShiftStart || assignment.ShiftEnd <= DateTimeOffset.UtcNow)
            throw Error("INVALID_SHIFT", "Choose a shift end after its start and after the current time.");
        if (!await db.DriverVehicles.AnyAsync(x => x.DriverId == assignment.DriverId && x.VehicleId == assignment.VehicleId, ct) ||
            !(await AreasAsync(assignment, ct)).Any(x => x.ServiceAreaId == assignment.ServiceAreaId))
            throw Error("ASSIGNMENT_INVALID", "Assign this vehicle and a service area valid throughout the shift to the driver first.");
        if (await db.FleetMissions.AnyAsync(x => x.Id != mission.Id &&
                (x.DriverId == assignment.DriverId || x.VehicleId == assignment.VehicleId), ct))
            throw Error("ASSIGNMENT_CONFLICT", "Release the previous driver or vehicle assignment first.");

        await RetireAsync(mission, ct);
        mission.Status = "Configured";
        mission.DriverId = assignment.DriverId;
        mission.VehicleId = assignment.VehicleId;
        mission.ServiceAreaId = assignment.ServiceAreaId;
        mission.ShiftStart = assignment.ShiftStart;
        mission.ShiftEnd = assignment.ShiftEnd;
        Record(mission, "Configure");
    }

    private async Task<(FleetMissionAssignment Assignment, List<ServiceArea> Areas)>
        RequireAssignmentAsync(FleetMission mission, CancellationToken ct)
    {
        var assignment = ToResponse(mission).Assignment ??
            throw Error("SETUP_REQUIRED", "Configure a driver, vehicle, area, and shift first.");
        if (assignment.ShiftEnd <= DateTimeOffset.UtcNow)
            throw Error("SHIFT_ENDED", "Configure a new working shift.");
        var areas = await AreasAsync(assignment, ct);
        if (!areas.Any(x => x.ServiceAreaId == assignment.ServiceAreaId))
            throw Error("AREA_UNAVAILABLE", "The assigned service area must be available throughout the shift.");
        return (assignment, areas);
    }

    private Task<List<ServiceArea>> AreasAsync(FleetMissionAssignment assignment, CancellationToken ct) =>
        eligibility.AssignedAreasAsync(assignment.DriverId, assignment.ShiftStart, assignment.ShiftEnd, ct);

    private async Task<List<FleetCandidate>> FindCandidatesAsync(Guid id, FleetMissionAssignment assignment,
        List<ServiceArea> areas, int[]? ids, CancellationToken ct)
    {
        var orders = eligibility.ScheduledOrders(id, assignment.DriverId, assignment.ShiftStart, assignment.ShiftEnd);
        if (ids is not null) orders = orders.Where(x => ids.Contains(x.CustomerOrderId));
        var rows = await orders.Include(x => x.DeliverySchedule).ThenInclude(x => x!.Items).ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        return rows.Select(x => DispatchEligibility.LocateOrder(x, areas, assignment.ShiftStart, assignment.ShiftEnd, now))
            .OfType<FleetCandidate>().ToList();
    }

    private async Task RetireAsync(FleetMission mission, CancellationToken ct)
    {
        if (await ClearCurrentAsync(mission.Id, ct) == 0) return;
        var previous = await FindPlanAsync(mission.Id, mission.Revision, ct)
            ?? throw Error("PLAN_NOT_FOUND", "The current mission plan was not found.");
        var retirement = NewPlan(mission, previous.DriverId, previous.VehicleId, previous.StartLat,
            previous.StartLng, previous.AreasJson);
        retirement.CostMode = previous.CostMode;
        db.FleetMissionPlans.Add(retirement);
    }

    private Task<int> ClearCurrentAsync(Guid id, CancellationToken ct) =>
        db.FleetMissionStops.Where(x => x.MissionId == id && x.IsCurrent)
            .ExecuteUpdateAsync(x => x.SetProperty(stop => stop.IsCurrent, false), ct);

    private static FleetMissionPlan NewPlan(FleetMission mission, int driverId, int vehicleId,
        double lat, double lng, string areas) => new()
        {
            MissionId = mission.Id,
            Revision = checked(++mission.Revision),
            DriverId = driverId,
            VehicleId = vehicleId,
            CreatedAt = DateTimeOffset.UtcNow,
            StartLat = lat,
            StartLng = lng,
            AreasJson = areas
        };

    private async Task<FleetMission> FindAsync(Guid id, CancellationToken ct, bool track = false) =>
        await (track ? db.FleetMissions.AsTracking() : db.FleetMissions.AsNoTracking())
            .SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw Error("MISSION_NOT_FOUND", "Fleet mission was not found.");

    private Task<FleetMissionPlan?> FindPlanAsync(Guid id, int revision, CancellationToken ct) =>
        db.FleetMissionPlans.AsNoTracking().Include(x => x.Stops)
            .SingleOrDefaultAsync(x => x.MissionId == id && x.Revision == revision, ct);

    private void Record(FleetMission mission, string action, string? status = null) =>
        db.FleetMissionEvents.Add(new FleetMissionEvent
        {
            MissionId = mission.Id,
            At = DateTimeOffset.UtcNow,
            Status = status ?? mission.Status,
            Action = action,
            DriverId = mission.DriverId,
            VehicleId = mission.VehicleId,
            ServiceAreaId = mission.ServiceAreaId,
            ShiftStart = mission.ShiftStart,
            ShiftEnd = mission.ShiftEnd
        });

    private static FleetMissionAssignment? Assignment(int? driver, int? vehicle, int? area,
        DateTimeOffset? start, DateTimeOffset? end) =>
        driver is int d && vehicle is int v && area is int a && start is { } s && end is { } e
            ? new(d, v, a, s, e) : null;

    private static FleetMissionResponse ToResponse(FleetMission mission) =>
        new(mission.Id, mission.Name, mission.Status, mission.Revision,
            Assignment(mission.DriverId, mission.VehicleId, mission.ServiceAreaId, mission.ShiftStart, mission.ShiftEnd));

    private static FleetMissionStopResponse ToResponse(FleetMissionStop stop) =>
        new(stop.OrderId, stop.Sequence, stop.ServiceAreaId, stop.Lat, stop.Lng, stop.WindowStart, stop.WindowEnd,
            stop.CompletedAt, stop.IsCurrent);

    private static FleetMissionPlanResponse ToResponse(FleetMissionPlan plan) =>
        new(plan.MissionId, plan.Revision, plan.DriverId, plan.VehicleId, plan.CreatedAt, plan.StartLat, plan.StartLng,
            plan.CostMode, plan.EstimatedCost, JsonSerializer.Deserialize<FleetAreaSnapshot[]>(plan.AreasJson, Json) ?? [],
            plan.Stops.OrderBy(x => x.Sequence).Select(ToResponse).ToArray());

    private static void RequireInactive(FleetMission mission)
    {
        if (mission.Status == "Active") throw Error("DEACTIVATE_FIRST", "Deactivate the mission before changing its assignment.");
    }

    private static void RequireActive(FleetMission mission)
    {
        if (mission.Status != "Active") throw Error("SETUP_REQUIRED", "Activate this Fleet mission first.");
    }

    private static BusinessException Error(string code, string message) => new(new ErrorDefinition($"FLEET_{code}", message));
}
