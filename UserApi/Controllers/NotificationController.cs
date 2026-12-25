using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserApi.Core.Models.DTOs;
using UserApi.Services;

namespace UserApi.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize(Roles = "Admin")]
public sealed class NotificationController(NotificationService notificationService) : ControllerBase
{
    [HttpPost("send-notification")]
    [ProducesResponseType<NotificationAcceptedResponseDto>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> SendNotification(
        [FromBody] SendNotificationRequestDto request,
        CancellationToken ct)
    {
        var response = await notificationService.SendNotificationAsync(
            request.UserId,
            request.Message,
            ct);

        return Accepted(response);
    }

    [HttpPost("process-card-transaction")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public IActionResult ProcessCardTransaction(
        [FromQuery, Required, StringLength(450)] string userId)
    {
        notificationService.ProcessCardTransaction(userId.Trim());
        return Accepted();
    }
}
