namespace UserApi.Core.Models.Outbox;

public enum OutboxMessageStatus
{
    Pending = 0,
    Processing = 1,
    Published = 2,
    RetryScheduled = 3,
    DeadLettered = 4,
    Cancelled = 5
}
