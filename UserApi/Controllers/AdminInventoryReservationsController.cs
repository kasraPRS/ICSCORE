using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.Interfaces.Inventory;
using UserApi.Core.Models.DTOs.Inventory;

namespace UserApi.Controllers;

[ApiController]
[Route("api/admin/inventory-reservations")]
[Authorize(Roles = "Admin,Operator")]
public class AdminInventoryReservationsController : ControllerBase
{
    private readonly IInventoryReservationService _reservations;
    private readonly InventoryReservationOptions _options;

    public AdminInventoryReservationsController(
        IInventoryReservationService reservations,
        IOptions<InventoryReservationOptions> options)
    {
        _reservations = reservations;
        _options = options.Value;
    }

    [HttpGet]
    public async Task<IActionResult> Query([FromQuery] InventoryReservationQueryDto query, CancellationToken ct)
    {
        var response = await _reservations.QueryAsync(query, ct);
        return Ok(response);
    }

    [HttpGet("{reservationId:long}")]
    public async Task<IActionResult> Get(long reservationId, CancellationToken ct)
    {
        var response = await _reservations.GetAsync(reservationId, null, requireOwnership: false, ct);
        return response is null ? NotFound() : Ok(response);
    }

    [HttpPost("{reservationId:long}/release")]
    public async Task<IActionResult> Release(
        long reservationId,
        [FromBody] ReleaseInventoryReservationRequestDto request,
        CancellationToken ct)
    {
        var response = await _reservations.ReleaseAsync(
            reservationId,
            string.IsNullOrWhiteSpace(request.Reason) ? "AdminReleased" : request.Reason,
            null,
            requireOwnership: false,
            ct);

        return Ok(response);
    }

    [HttpPost("jobs/release-expired")]
    public async Task<IActionResult> ReleaseExpired(CancellationToken ct)
    {
        var released = await _reservations.ReleaseExpiredBatchAsync(_options.ExpirationBatchSize, ct);
        return Ok(new { released });
    }
}
