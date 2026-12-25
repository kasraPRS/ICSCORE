namespace UserApi.Services.Outbox;

public static class OutboxEventTypes
{
    public const string FulfillmentRegistrationRequested = "fulfillment.registration-requested.v1";
    public const string RefundCompleted = "payment.refund-completed.v1";
    public const string OperationalAssignmentCompleted = "mission.assignment-completed.v1";
}
