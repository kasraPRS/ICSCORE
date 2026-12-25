namespace UserApi.Core.Models.Inventory;

public enum InventoryReservationStatus
{
    Pending = 0,
    Active = 1,
    Captured = 2,
    Released = 3,
    Expired = 4,
    Failed = 5
}
