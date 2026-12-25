using Microsoft.AspNetCore.Mvc;
using UserApi.Core.Interfaces;
using UserApi.Core.Models.DTOs.Delivery;

namespace UserApi.Controllers;

[ApiController]
[Route("api/delivery")]
public class DeliveryScheduleController : ControllerBase
{
    private readonly IDeliveryScheduleService _deliveryScheduleService;

    public DeliveryScheduleController(IDeliveryScheduleService deliveryScheduleService)
    {
        _deliveryScheduleService = deliveryScheduleService;
    }

    [HttpGet("policy")]
    public async Task<IActionResult> GetPolicy(CancellationToken ct)
    {
        var response = await _deliveryScheduleService.GetPolicyAsync(ct);
        return response.Success ? Ok(response.Data) : BadRequest(new { response.Code, response.Message });
    }

    [HttpGet("dates")]
    public async Task<IActionResult> GetAvailableDates(CancellationToken ct)
    {
        var response = await _deliveryScheduleService.GetAvailableDatesAsync(ct);
        return response.Success ? Ok(response.Data) : BadRequest(new { response.Code, response.Message });
    }

    [HttpGet("dates/{date}/slots")]
    public async Task<IActionResult> GetSlotsForDate(string date, CancellationToken ct)
    {
        var response = await _deliveryScheduleService.GetAvailableSlotsForDateAsync(date, ct);
        return response.Success ? Ok(response.Data) : BadRequest(new { response.Code, response.Message });
    }

    [HttpGet("preview/default")]
    public async Task<IActionResult> PreviewDefaultSchedule(
        [FromQuery] string startDate,
        [FromQuery] string? time,
        [FromQuery] int? intervalDays,
        [FromQuery] int? count,
        CancellationToken ct)
    {
        var response = await _deliveryScheduleService.BuildDefaultPreviewAsync(
            startDate,
            time,
            intervalDays,
            count,
            ct);

        return response.Success ? Ok(response.Data) : BadRequest(new { response.Code, response.Message });
    }

    [HttpPost("validate")]
    public async Task<IActionResult> ValidateSchedule(
        [FromBody] ValidateDeliveryScheduleRequestDto request,
        CancellationToken ct)
    {
        var response = await _deliveryScheduleService.ValidateScheduleAsync(request, ct);
        return response.Success ? Ok(response.Data) : BadRequest(new { response.Code, response.Message });
    }
}
