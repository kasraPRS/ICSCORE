using System.Text.Json.Serialization;
using UserApi.Core.Models;

namespace UserApi.Core.Models.Inventory;

public class InventoryReservationItem
{
    public long InventoryReservationItemId { get; set; }
    public long InventoryReservationId { get; set; }
    public int ProductId { get; set; }
    public string ProductSkuSnapshot { get; set; } = null!;
    public string ProductNameSnapshot { get; set; } = null!;
    public decimal Quantity { get; set; }
    public InventoryReservationStatus Status { get; set; } = InventoryReservationStatus.Active;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [JsonIgnore]
    public InventoryReservation Reservation { get; set; } = null!;

    [JsonIgnore]
    public Product Product { get; set; } = null!;
}
