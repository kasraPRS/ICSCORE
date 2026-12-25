using Hangfire;
using UserApi.Services;

namespace YourNamespace.Services;

public class JobScheduler(
    IBackgroundJobClient backgroundJobClient,
    NotificationService notificationService)
{
    public void ScheduleJob(string userId, DateTime notifyTime, DateTime transactionTime)
    {
        backgroundJobClient.Schedule(
            () => notificationService.SendNotificationAsync(
                userId,
                "Your scheduled notification message",
                CancellationToken.None),
            notifyTime - DateTime.UtcNow);

        backgroundJobClient.Schedule(
            () => notificationService.ProcessCardTransaction(userId),
            transactionTime - DateTime.UtcNow);
    }
}
