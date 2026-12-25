using UserApi.Core.Models;
using UserApi.Core.Models.Orders;

namespace UserApi.Core.Interfaces.Orders;

public interface IOrderStateMachine
{
    IReadOnlyList<OrderTransitionDefinition> GetDefinitions();

    IReadOnlyList<OrderTransitionDefinition> GetAllowedTransitions(
        CustomerOrder order,
        OrderActorType actorType);

    Task<OrderTransitionResult> TransitionAsync(
        int orderId,
        OrderTransitionContext context,
        CancellationToken ct = default);

    Task<OrderRefund> RequestRefundAsync(
        int orderId,
        OrderRefundRequest request,
        OrderTransitionContext context,
        CancellationToken ct = default);
}

public sealed record OrderTransitionDefinition(
    CustomerOrderStatus FromStatus,
    CustomerOrderStatus ToStatus,
    OrderTransitionTrigger Trigger,
    IReadOnlySet<OrderActorType> AllowedActors,
    bool RequiresReason = false,
    bool IsTerminalTransition = false,
    bool IsSensitive = false,
    bool AllowsAdministrativeOverride = false);

public sealed class OrderTransitionContext
{
    public OrderTransitionTrigger Trigger { get; set; }
    public OrderActorType ActorType { get; set; }
    public string? ActorUserId { get; set; }
    public string? Reason { get; set; }
    public int? ExpectedStateVersion { get; set; }
    public bool IsAdministrativeOverride { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? CorrelationId { get; set; }
    public string? ExternalReference { get; set; }
    public string? IpAddress { get; set; }
    public string? FailureCode { get; set; }
    public Dictionary<string, string?> Metadata { get; set; } = new();
}

public sealed class OrderTransitionResult
{
    public int OrderId { get; set; }
    public CustomerOrderStatus FromStatus { get; set; }
    public CustomerOrderStatus ToStatus { get; set; }
    public int StateVersion { get; set; }
    public bool IsIdempotentReplay { get; set; }
    public long? HistoryId { get; set; }
}

public sealed class OrderRefundRequest
{
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "IRR";
    public string? Reason { get; set; }
    public string? ExternalReference { get; set; }
    public string? IdempotencyKey { get; set; }
}
