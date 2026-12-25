namespace UserApi.Core.Models;

public class NotificationRequest
{
    public int Id { get; set; }
    public string UserId { get; set; } = null!;
    public string Message { get; set; } = null!;
}
