using UserApi.Core.Models;
using UserApi.Core.Models.Orders;
using System.ComponentModel.DataAnnotations;

namespace UserApi.Core.DTOs.Orders;

public sealed class OrderStateDto
{
    public int OrderId { get; set; }
    public CustomerOrderStatus Status { get; set; }
    public string PaymentStatus { get; set; } = "";
    public string? FulfillmentState { get; set; }
    public int StateVersion { get; set; }
    public DateTime? CurrentStateChangedAtUtc { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public DateTime? ExpiredAtUtc { get; set; }
    public string? CancellationReason { get; set; }
    public string? ManualReviewReason { get; set; }
    public int FulfillmentRetryCount { get; set; }
}

public sealed class OrderTransitionRequestDto
{
    public OrderTransitionTrigger Trigger { get; set; }
    public CustomerOrderStatus? ToStatus { get; set; }
    public string? Reason { get; set; }
    public int? ExpectedStateVersion { get; set; }
    public bool IsAdministrativeOverride { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? CorrelationId { get; set; }
    public string? ExternalReference { get; set; }
    public string? FailureCode { get; set; }
    public Dictionary<string, string?> Metadata { get; set; } = new();
}

public sealed class OrderCancelRequestDto
{
    public string? Reason { get; set; }
    public int? ExpectedStateVersion { get; set; }
    public string? IdempotencyKey { get; set; }
}

public sealed class OrderManualReviewRequestDto
{
    public string? Reason { get; set; }
    public int? ExpectedStateVersion { get; set; }
    public string? IdempotencyKey { get; set; }
}

public sealed class OrderRefundRequestDto
{
    [Range(typeof(decimal), "0.01", "9999999999999999.99")]
    public decimal Amount { get; set; }

    [Required]
    [StringLength(10, MinimumLength = 3)]
    [RegularExpression("^[A-Z]{3,10}$")]
    public string Currency { get; set; } = "IRR";

    [Required]
    [StringLength(500, MinimumLength = 3)]
    public string? Reason { get; set; }

    [StringLength(160)]
    public string? ExternalReference { get; set; }

    [Required]
    [StringLength(160, MinimumLength = 8)]
    public string? IdempotencyKey { get; set; }
}

public sealed class OrderTransitionDefinitionDto
{
    public CustomerOrderStatus FromStatus { get; set; }
    public CustomerOrderStatus ToStatus { get; set; }
    public OrderTransitionTrigger Trigger { get; set; }
    public IReadOnlyCollection<OrderActorType> AllowedActors { get; set; } = Array.Empty<OrderActorType>();
    public bool RequiresReason { get; set; }
    public bool IsSensitive { get; set; }
    public bool IsTerminalTransition { get; set; }
}

public sealed class OrderStatusHistoryDto
{
    public long OrderStatusHistoryId { get; set; }
    public int OrderId { get; set; }
    public CustomerOrderStatus FromStatus { get; set; }
    public CustomerOrderStatus ToStatus { get; set; }
    public OrderTransitionTrigger Trigger { get; set; }
    public OrderActorType ActorType { get; set; }
    public string? ActorUserId { get; set; }
    public string? Reason { get; set; }
    public int StateVersion { get; set; }
    public bool IsAdministrativeOverride { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? CorrelationId { get; set; }
    public string? ExternalReference { get; set; }
    public string? FailureCode { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class OrderRefundDto
{
    public long OrderRefundId { get; set; }
    public int OrderId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "IRR";
    public OrderRefundStatus Status { get; set; }
    public string? Reason { get; set; }
    public string? ExternalReference { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}
