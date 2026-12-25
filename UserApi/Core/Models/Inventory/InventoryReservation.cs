using System.Text.Json.Serialization;

namespace UserApi.Core.Models.Inventory;

public class InventoryReservation
{
    public long InventoryReservationId { get; set; }
    public string ReservationNumber { get; set; } = null!;
    public string? UserId { get; set; }
    public int? BasketId { get; set; }
    public string? CheckoutId { get; set; }
    public int? OrderId { get; set; }
    public InventoryReservationStatus Status { get; set; } = InventoryReservationStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? CapturedAt { get; set; }
    public DateTime? ReleasedAt { get; set; }
    public string? ReleaseReason { get; set; }
    public string? IdempotencyKey { get; set; }
    public string PayloadHash { get; set; } = null!;
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public uint Version { get; set; }

    [JsonIgnore]
    public ICollection<InventoryReservationItem> Items { get; set; } = new List<InventoryReservationItem>();
}
