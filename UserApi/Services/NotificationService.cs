using UserApi.Core.Models;
using UserApi.Core.Models.DTOs;
using UserApi.Data;

namespace UserApi.Services;

public sealed class NotificationService(
    ApiDbContext db,
    ILogger<NotificationService> logger)
{
    public async Task<NotificationAcceptedResponseDto> SendNotificationAsync(
        string userId,
        string message,
        CancellationToken ct = default)
    {
        var notification = new NotificationRequest
        {
            UserId = userId.Trim(),
            Message = message.Trim()
        };

        db.NotificationRequests.Add(notification);
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "Notification {NotificationId} queued for user {UserId}",
            notification.Id,
            notification.UserId);

        return new NotificationAcceptedResponseDto(notification.Id, notification.UserId);
    }

    public void ProcessCardTransaction(string userId)
    {
        logger.LogInformation(
            "Administrative card transaction simulation requested for user {UserId}",
            userId);
    }
}
