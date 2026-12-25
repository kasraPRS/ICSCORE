namespace UserApi.Core.Models.Orders;

public enum OrderRefundStatus
{
    Requested = 1,
    Processing = 2,
    Completed = 3,
    Failed = 4,
    Cancelled = 5
}
