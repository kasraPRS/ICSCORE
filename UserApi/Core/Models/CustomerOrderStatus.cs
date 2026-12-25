namespace UserApi.Core.Models
{
    public enum CustomerOrderStatus
    {
        Draft = 0,
        Submitted = 1,
        SentToFulfillment = 2,
        Processing = 3,
        Delivering = 4,
        Delivered = 5,
        ManualReview = 80,
        Failed = 90,
        Expired = 98,
        Cancelled = 99
    }
}
