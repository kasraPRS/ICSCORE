namespace UserApi.Core.Domain.Delivery.Enums;

public enum DeliveryAuditAction
{
    PolicyUpdated = 1,
    PolicyActivated = 2,
    TimeWindowCreated = 3,
    TimeWindowUpdated = 4,
    TimeWindowDeleted = 5,
    SlotOpened = 6,
    SlotClosed = 7,
    SlotCapacityChanged = 8,
    BlackoutCreated = 9,
    BlackoutUpdated = 10,
    BlackoutDeleted = 11,
}
