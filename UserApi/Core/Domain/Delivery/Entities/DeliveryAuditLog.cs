using UserApi.Core.Domain.Delivery.Enums;

namespace UserApi.Core.Domain.Delivery.Entities;

public class DeliveryAuditLog
{
    public int DeliveryAuditLogId { get; private set; }
    public DeliveryAuditAction Action { get; private set; }
    public string EntityType { get; private set; } = null!;
    public int? EntityId { get; private set; }
    public string? UserId { get; private set; }
    public string? UserEmail { get; private set; }
    public string? OldValuesJson { get; private set; }
    public string? NewValuesJson { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    private DeliveryAuditLog() { }

    public static DeliveryAuditLog Create(
        DeliveryAuditAction action,
        string entityType,
        int? entityId,
        string? userId,
        string? userEmail,
        string? oldValuesJson,
        string? newValuesJson) =>
        new()
        {
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            UserId = userId,
            UserEmail = userEmail,
            OldValuesJson = oldValuesJson,
            NewValuesJson = newValuesJson,
        };
}
