using System.ComponentModel.DataAnnotations;

namespace UserApi.Core.Models.DTOs;

public sealed class SendNotificationRequestDto
{
    [Required]
    [StringLength(450, MinimumLength = 1)]
    public string UserId { get; init; } = "";

    [Required]
    [StringLength(500, MinimumLength = 1)]
    public string Message { get; init; } = "";
}

public sealed record NotificationAcceptedResponseDto(
    int NotificationId,
    string UserId);
