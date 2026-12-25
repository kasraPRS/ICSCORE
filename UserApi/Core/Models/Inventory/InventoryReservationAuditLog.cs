namespace UserApi.Core.Models.Inventory;

public class InventoryReservationAuditLog
{
    public long InventoryReservationAuditLogId { get; set; }
    public long? InventoryReservationId { get; set; }
    public string Action { get; set; } = null!;
    public string? PreviousStatus { get; set; }
    public string? NewStatus { get; set; }
    public string? UserId { get; set; }
    public int? OrderId { get; set; }
    public int? BasketId { get; set; }
    public string? Reason { get; set; }
    public string? Details { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
