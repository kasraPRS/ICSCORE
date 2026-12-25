using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserApi.Core.Interfaces;
using UserApi.Core.Models.DTOs.Delivery.Admin;

namespace UserApi.Controllers;

[ApiController]
[Route("api/admin/delivery")]
[Authorize]
public class AdminDeliveryController : ControllerBase
{
    private readonly IAdminDeliveryService _adminDelivery;

    public AdminDeliveryController(IAdminDeliveryService adminDelivery) =>
        _adminDelivery = adminDelivery;

    // ── Policy (Admin only for writes; Operator can read) ──

    [HttpGet("policy")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> GetPolicies(CancellationToken ct)
    {
        var items = await _adminDelivery.GetPoliciesAsync(ct);
        return Ok(items);
    }

    [HttpPut("policy")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdatePolicy(
        [FromBody] UpdateDeliveryPolicyRequestDto request,
        CancellationToken ct)
    {
        var result = await _adminDelivery.UpdatePolicyAsync(
            request,
            GetUserId(),
            GetUserEmail(),
            ct);
        return Ok(result);
    }

    [HttpPost("policy/activate/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ActivatePolicy(int id, CancellationToken ct)
    {
        var result = await _adminDelivery.ActivatePolicyAsync(id, GetUserId(), GetUserEmail(), ct);
        return Ok(result);
    }

    // ── Time Windows ──

    [HttpGet("time-windows")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> GetTimeWindows(CancellationToken ct)
    {
        var items = await _adminDelivery.GetTimeWindowsAsync(ct);
        return Ok(items);
    }

    [HttpGet("time-windows/{id:int}")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> GetTimeWindow(int id, CancellationToken ct)
    {
        var item = await _adminDelivery.GetTimeWindowAsync(id, ct);
        return Ok(item);
    }

    [HttpPost("time-windows")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateTimeWindow(
        [FromBody] CreateTimeWindowRequestDto request,
        CancellationToken ct)
    {
        var item = await _adminDelivery.CreateTimeWindowAsync(
            request,
            GetUserId(),
            GetUserEmail(),
            ct);
        return Ok(item);
    }

    [HttpPut("time-windows/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateTimeWindow(
        int id,
        [FromBody] UpdateTimeWindowRequestDto request,
        CancellationToken ct)
    {
        var item = await _adminDelivery.UpdateTimeWindowAsync(
            id,
            request,
            GetUserId(),
            GetUserEmail(),
            ct);
        return Ok(item);
    }

    [HttpDelete("time-windows/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteTimeWindow(int id, CancellationToken ct)
    {
        await _adminDelivery.DeleteTimeWindowAsync(id, GetUserId(), GetUserEmail(), ct);
        return Ok();
    }

    // ── Day Slots ──

    [HttpGet("slots")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> GetSlots([FromQuery] AdminSlotFilterDto filter, CancellationToken ct)
    {
        var items = await _adminDelivery.GetSlotsAsync(filter, ct);
        return Ok(items);
    }

    [HttpPost("slots/{id:int}/close")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> CloseSlot(int id, CancellationToken ct)
    {
        var item = await _adminDelivery.CloseSlotAsync(id, GetUserId(), GetUserEmail(), ct);
        return Ok(item);
    }

    [HttpPost("slots/{id:int}/open")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> OpenSlot(int id, CancellationToken ct)
    {
        var item = await _adminDelivery.OpenSlotAsync(id, GetUserId(), GetUserEmail(), ct);
        return Ok(item);
    }

    [HttpPut("slots/{id:int}/capacity")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ChangeSlotCapacity(
        int id,
        [FromBody] ChangeSlotCapacityRequestDto request,
        CancellationToken ct)
    {
        var item = await _adminDelivery.ChangeSlotCapacityAsync(
            id,
            request,
            GetUserId(),
            GetUserEmail(),
            ct);
        return Ok(item);
    }

    // ── Blackout Dates (Admin only) ──

    [HttpGet("blackout-dates")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetBlackoutDates(CancellationToken ct)
    {
        var items = await _adminDelivery.GetBlackoutDatesAsync(ct);
        return Ok(items);
    }

    [HttpPost("blackout-dates")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateBlackoutDate(
        [FromBody] CreateBlackoutDateRequestDto request,
        CancellationToken ct)
    {
        var item = await _adminDelivery.CreateBlackoutDateAsync(
            request,
            GetUserId(),
            GetUserEmail(),
            ct);
        return Ok(item);
    }

    [HttpPut("blackout-dates/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateBlackoutDate(
        int id,
        [FromBody] UpdateBlackoutDateRequestDto request,
        CancellationToken ct)
    {
        var item = await _adminDelivery.UpdateBlackoutDateAsync(
            id,
            request,
            GetUserId(),
            GetUserEmail(),
            ct);
        return Ok(item);
    }

    [HttpDelete("blackout-dates/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteBlackoutDate(int id, CancellationToken ct)
    {
        await _adminDelivery.DeleteBlackoutDateAsync(id, GetUserId(), GetUserEmail(), ct);
        return Ok();
    }

    // ── Reservations ──

    [HttpGet("reservations")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> GetReservations(
        [FromQuery] AdminReservationFilterDto filter,
        CancellationToken ct)
    {
        var items = await _adminDelivery.GetReservationsAsync(filter, ct);
        return Ok(items);
    }

    private string? GetUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier);

    private string? GetUserEmail() =>
        User.FindFirstValue(ClaimTypes.Email);
}
