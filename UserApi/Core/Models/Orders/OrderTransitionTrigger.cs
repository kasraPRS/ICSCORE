namespace UserApi.Core.Models.Orders;

public enum OrderTransitionTrigger
{
    CustomerCheckout = 1,
    PaymentStarted = 2,
    PaymentVerified = 3,
    PaymentFailed = 4,
    PaymentCallback = 5,
    AdminConfirmation = 6,
    FulfillmentAccepted = 7,
    FulfillmentProcessing = 8,
    FulfillmentCompleted = 9,
    FulfillmentFailed = 10,
    CustomerCancellation = 11,
    AdminCancellation = 12,
    OrderExpired = 13,
    ManualReviewRequested = 14,
    ManualReviewApproved = 15,
    ManualReviewRejected = 16,
    RefundRequested = 17,
    RefundCompleted = 18,
    RefundFailed = 19,
    FulfillmentRetry = 20,
    AdministrativeOverride = 21,
    InternalOrderRegistered = 22
}
