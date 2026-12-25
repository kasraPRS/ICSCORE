using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserApi.Core.Models.DTOs.Fleet;
using UserApi.Services.Fleet;

namespace UserApi.Controllers;

[ApiController]
[Authorize(Roles = "Admin,Operator")]
[Route("api/admin/fleet")]
public sealed class AdminFleetController(FleetService fleet) : ControllerBase
{
    [HttpGet("drivers")]
    public Task<List<DriverResponse>> ListDrivers(CancellationToken ct) => fleet.ListDriversAsync(ct);

    [HttpGet("drivers/{driverId:int}")]
    public Task<DriverResponse> GetDriver(int driverId, CancellationToken ct) => fleet.GetDriverAsync(driverId, ct);

    [HttpGet("service-areas")]
    public Task<List<FleetServiceAreaResponse>> ListServiceAreas(CancellationToken ct) =>
        fleet.ListServiceAreasAsync(ct);

    [HttpPut("drivers/{driverId:int}/assignments")]
    [Authorize(Roles = "Admin")]
    public Task<DriverResponse> ReplaceAssignments(
        int driverId, [FromBody] DriverAssignmentsRequest request, CancellationToken ct) =>
        fleet.ReplaceAssignmentsAsync(driverId, request, ct);

    [HttpPost("drivers")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<DriverResponse>> RegisterDriver(
        [FromBody] DriverRegistrationRequest request, CancellationToken ct)
    {
        var driver = await fleet.RegisterDriverAsync(request, ct);
        return CreatedAtAction(nameof(GetDriver), new { driverId = driver.DriverId }, driver);
    }

    [HttpPut("drivers/{driverId:int}")]
    [Authorize(Roles = "Admin")]
    public Task<DriverResponse> UpdateDriver(
        int driverId, [FromBody] DriverRegistrationRequest request, CancellationToken ct) =>
        fleet.UpdateDriverAsync(driverId, request, ct);

    [HttpDelete("drivers/{driverId:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<NoContentResult> DeleteDriver(int driverId, CancellationToken ct)
    {
        await fleet.DeleteDriverAsync(driverId, ct);
        return NoContent();
    }

    [HttpGet("vehicles")]
    public Task<List<VehicleResponse>> ListVehicles(CancellationToken ct) => fleet.ListVehiclesAsync(ct);

    [HttpGet("vehicles/{vehicleId:int}")]
    public Task<VehicleResponse> GetVehicle(int vehicleId, CancellationToken ct) => fleet.GetVehicleAsync(vehicleId, ct);

    [HttpPost("vehicles")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<VehicleResponse>> RegisterVehicle(
        [FromBody] VehicleRegistrationRequest request, CancellationToken ct)
    {
        var vehicle = await fleet.RegisterVehicleAsync(request, ct);
        return CreatedAtAction(nameof(GetVehicle), new { vehicleId = vehicle.VehicleId }, vehicle);
    }

    [HttpPut("vehicles/{vehicleId:int}")]
    [Authorize(Roles = "Admin")]
    public Task<VehicleResponse> UpdateVehicle(
        int vehicleId, [FromBody] VehicleRegistrationRequest request, CancellationToken ct) =>
        fleet.UpdateVehicleAsync(vehicleId, request, ct);

    [HttpDelete("vehicles/{vehicleId:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<NoContentResult> DeleteVehicle(int vehicleId, CancellationToken ct)
    {
        await fleet.DeleteVehicleAsync(vehicleId, ct);
        return NoContent();
    }

    [HttpPut("drivers/{driverId:int}/vehicles/{vehicleId:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<NoContentResult> AssignVehicle(int driverId, int vehicleId, CancellationToken ct)
    {
        await fleet.AssignVehicleAsync(driverId, vehicleId, ct);
        return NoContent();
    }

    [HttpDelete("drivers/{driverId:int}/vehicles/{vehicleId:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<NoContentResult> UnassignVehicle(int driverId, int vehicleId, CancellationToken ct)
    {
        await fleet.UnassignVehicleAsync(driverId, vehicleId, ct);
        return NoContent();
    }

    [HttpGet("missions")]
    [Authorize(Roles = "Admin")]
    public Task<List<FleetMissionResponse>> ListMissions([FromServices] FleetMissionService missions, CancellationToken ct) =>
        missions.ListAsync(ct);

    [HttpGet("missions/{id:guid}")]
    [Authorize(Roles = "Admin")]
    public Task<FleetMissionResponse> GetMission(Guid id, [FromServices] FleetMissionService missions, CancellationToken ct) =>
        missions.GetAsync(id, ct);

    [HttpPost("missions")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<FleetMissionResponse>> CreateMission([FromBody] FleetMissionCreateRequest request,
        [FromServices] FleetMissionService missions, CancellationToken ct)
    {
        var mission = await missions.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetMission), new { id = mission.Id }, mission);
    }

    [HttpPut("missions/{id:guid}/assignment")]
    [Authorize(Roles = "Admin")]
    public Task<FleetMissionResponse> AssignMission(Guid id, [FromBody] FleetMissionAssignment request,
        [FromServices] FleetMissionService missions, CancellationToken ct) => missions.AssignAsync(id, request, ct);

    [HttpDelete("missions/{id:guid}/assignment")]
    [Authorize(Roles = "Admin")]
    public Task<FleetMissionResponse> ReleaseMission(Guid id, [FromServices] FleetMissionService missions, CancellationToken ct) =>
        missions.ReleaseAsync(id, ct);

    [HttpPut("missions/{id:guid}/activation")]
    [Authorize(Roles = "Admin")]
    public Task<FleetMissionResponse> ActivateMission(Guid id, [FromServices] FleetMissionService missions, CancellationToken ct) =>
        missions.SetActiveAsync(id, true, ct);

    [HttpDelete("missions/{id:guid}/activation")]
    [Authorize(Roles = "Admin")]
    public Task<FleetMissionResponse> DeactivateMission(Guid id, [FromServices] FleetMissionService missions, CancellationToken ct) =>
        missions.SetActiveAsync(id, false, ct);

    [HttpGet("missions/{id:guid}/history")]
    [Authorize(Roles = "Admin")]
    public Task<List<FleetMissionEventResponse>> MissionHistory(Guid id, [FromServices] FleetMissionService missions, CancellationToken ct) =>
        missions.HistoryAsync(id, ct);

    [HttpGet("missions/{id:guid}/candidates")]
    [Authorize(Roles = "Admin")]
    public Task<List<FleetCandidate>> DispatchCandidates(Guid id, [FromServices] FleetMissionService missions, CancellationToken ct) =>
        missions.CandidatesAsync(id, ct);

    [HttpGet("missions/{id:guid}/allocations")]
    [Authorize(Roles = "Admin")]
    public Task<List<FleetAllocation>> DispatchAllocations(Guid id, [FromServices] FleetMissionService missions, CancellationToken ct) =>
        missions.AllocationsAsync(id, ct);

    [HttpGet("missions/{id:guid}/plans")]
    [Authorize(Roles = "Admin")]
    public Task<List<FleetMissionPlanSummary>> MissionPlans(Guid id, [FromServices] FleetMissionService missions, CancellationToken ct) =>
        missions.PlansAsync(id, ct);

    [HttpGet("missions/{id:guid}/plans/current")]
    [Authorize(Roles = "Admin")]
    public Task<FleetMissionPlanResponse?> CurrentMissionPlan(Guid id, [FromServices] FleetMissionService missions, CancellationToken ct) =>
        missions.GetPlanAsync(id, null, ct);

    [HttpGet("missions/{id:guid}/plans/{revision:int}")]
    [Authorize(Roles = "Admin")]
    public Task<FleetMissionPlanResponse?> MissionPlan(Guid id, int revision,
        [FromServices] FleetMissionService missions, CancellationToken ct) => missions.GetPlanAsync(id, revision, ct);

    [HttpPost("missions/{id:guid}/plans")]
    [Authorize(Roles = "Admin")]
    public Task<FleetMissionPlanResponse> PublishMissionPlan(Guid id, [FromBody] FleetPublishPlanRequest request,
        [FromServices] FleetMissionService missions, CancellationToken ct) => missions.PublishAsync(id, request, ct);

    [HttpPost("missions/{id:guid}/plans/replan")]
    [Authorize(Roles = "Admin")]
    public Task<FleetMissionPlanResponse> ReplanMission(Guid id,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] FleetReplanRequest? request,
        [FromServices] FleetMissionService missions, CancellationToken ct) => missions.ReplanAsync(id, request, ct);

    [HttpPut("missions/{id:guid}/plans/{revision:int}/stops/{orderId:int}/completion")]
    [Authorize(Roles = "Admin")]
    public Task<FleetMissionStopResponse> CompleteMissionStop(Guid id, int revision, int orderId,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] FleetCompleteStopRequest? request,
        [FromServices] FleetMissionService missions, CancellationToken ct) => missions.CompleteAsync(id, revision, orderId, request, ct);
}
