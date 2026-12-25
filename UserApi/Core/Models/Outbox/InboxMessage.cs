namespace UserApi.Core.Models.Outbox;

public sealed class InboxMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EventId { get; set; }
    public string EventType { get; set; } = "";
    public string Consumer { get; set; } = "";
    public string? IdempotencyKey { get; set; }
    public string? CorrelationId { get; set; }
    public DateTime ProcessedAtUtc { get; set; } = DateTime.UtcNow;
}
