namespace UserApi.Core.Models.Orders;

public enum OrderActorType
{
    Customer = 1,
    Admin = 2,
    PaymentSystem = 3,
    FulfillmentSystem = 4,
    BackgroundJob = 5,
    InternalSystem = 6
}
