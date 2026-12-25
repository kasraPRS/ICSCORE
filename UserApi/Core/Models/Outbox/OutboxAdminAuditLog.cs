namespace UserApi.Core.Models.Outbox;

public sealed class OutboxAdminAuditLog
{
    public long OutboxAdminAuditLogId { get; set; }
    public Guid? OutboxMessageId { get; set; }
    public string Action { get; set; } = "";
    public string? ActorUserId { get; set; }
    public string? CorrelationId { get; set; }
    public string? Reason { get; set; }
    public string? MetadataJson { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
