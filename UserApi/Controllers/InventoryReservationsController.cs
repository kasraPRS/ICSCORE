using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserApi.Core.Interfaces.Inventory;
using UserApi.Core.Models.DTOs.Inventory;

namespace UserApi.Controllers;

[ApiController]
[Route("api/inventory-reservations")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class InventoryReservationsController : ControllerBase
{
    private readonly IInventoryReservationService _reservations;

    public InventoryReservationsController(IInventoryReservationService reservations)
    {
        _reservations = reservations;
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateInventoryReservationRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized();

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
            request.IdempotencyKey = idempotencyKey;

        var response = await _reservations.CreateAsync(request, userId, userId, ct);
        return Ok(response);
    }

    [HttpGet("{reservationId:long}")]
    public async Task<IActionResult> Get(long reservationId, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized();

        var response = await _reservations.GetAsync(reservationId, userId, requireOwnership: true, ct);
        return response is null ? NotFound() : Ok(response);
    }

    [HttpGet("by-order/{orderId:int}")]
    public async Task<IActionResult> GetByOrder(int orderId, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized();

        var response = await _reservations.GetByOrderAsync(orderId, userId, requireOwnership: true, ct);
        return response is null ? NotFound() : Ok(response);
    }

    [HttpPost("{reservationId:long}/release")]
    public async Task<IActionResult> Release(
        long reservationId,
        [FromBody] ReleaseInventoryReservationRequestDto request,
        CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized();

        var response = await _reservations.ReleaseAsync(
            reservationId,
            string.IsNullOrWhiteSpace(request.Reason) ? "UserReleased" : request.Reason,
            userId,
            requireOwnership: true,
            ct);

        return Ok(response);
    }
}
