using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using UserApi.Core.Interfaces.Orders;
using UserApi.Core.Interfaces.Payments;
using UserApi.Core.DTOs.Orders;
using UserApi.Core.Models.Orders;
using UserApi.Core.Models.DTOs.Payments;
using UserApi.Data;

namespace UserApi.Controllers;

[ApiController]
[Route("api/admin/orders")]
[Authorize(Roles = "Admin,Operator")]
public class AdminOrdersController : ControllerBase
{
    private readonly ApiDbContext _db;
    private readonly IOrderStateMachine _stateMachine;
    private readonly IWalletPaymentService _payments;

    public AdminOrdersController(
        ApiDbContext db,
        IOrderStateMachine stateMachine,
        IWalletPaymentService payments)
    {
        _db = db;
        _stateMachine = stateMachine;
        _payments = payments;
    }

    /// <summary>
    /// Returns all customer orders (newest first).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int pageSize = 50,
        [FromQuery] DateTime? beforeCreatedAt = null,
        [FromQuery] int? beforeOrderId = null,
        CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 200);
        var orders = await OrderMapper.LoadAllSummariesAsync(
            _db,
            pageSize,
            beforeCreatedAt,
            beforeOrderId,
            ct);
        var last = orders.LastOrDefault();
        if (last is not null)
        {
            Response.Headers["X-Next-Created-At"] = last.CreatedAt.ToUniversalTime().ToString("O");
            Response.Headers["X-Next-Order-Id"] = last.CustomerOrderId.ToString();
        }
        return Ok(orders);
    }

    /// <summary>
    /// Returns full order details including items and delivery schedule.
    /// </summary>
    [HttpGet("{orderId:int}")]
    public async Task<IActionResult> Get(int orderId, CancellationToken ct)
    {
        var order = await OrderMapper.LoadAsync(_db, orderId, ct);
        return order is null ? NotFound() : Ok(order);
    }

    [HttpGet("{orderId:int}/state")]
    public async Task<IActionResult> GetState(int orderId, CancellationToken ct)
    {
        var state = await _db.CustomerOrders
            .AsNoTracking()
            .Where(x => x.CustomerOrderId == orderId)
            .Select(x => new OrderStateDto
            {
                OrderId = x.CustomerOrderId,
                Status = x.Status,
                PaymentStatus = x.PaymentStatus,
                FulfillmentState = x.FulfillmentState,
                StateVersion = x.StateVersion,
                CurrentStateChangedAtUtc = x.CurrentStateChangedAtUtc,
                ExpiresAtUtc = x.ExpiresAtUtc,
                CancelledAtUtc = x.CancelledAtUtc,
                ExpiredAtUtc = x.ExpiredAtUtc,
                CancellationReason = x.CancellationReason,
                ManualReviewReason = x.ManualReviewReason,
                FulfillmentRetryCount = x.FulfillmentRetryCount
            })
            .FirstOrDefaultAsync(ct);

        return state is null ? NotFound() : Ok(state);
    }

    [HttpGet("{orderId:int}/allowed-transitions")]
    public async Task<IActionResult> GetAllowedTransitions(int orderId, CancellationToken ct)
    {
        var order = await _db.CustomerOrders.AsNoTracking().FirstOrDefaultAsync(x => x.CustomerOrderId == orderId, ct);
        if (order is null)
            return NotFound();

        var allowed = _stateMachine.GetAllowedTransitions(order, OrderActorType.Admin)
            .Select(MapDefinition)
            .ToList();
        return Ok(allowed);
    }

    [HttpGet("{orderId:int}/status-history")]
    public async Task<IActionResult> GetHistory(int orderId, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        var exists = await _db.CustomerOrders.AnyAsync(x => x.CustomerOrderId == orderId, ct);
        if (!exists)
            return NotFound();

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var history = await _db.OrderStatusHistories
            .AsNoTracking()
            .Where(x => x.OrderId == orderId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new OrderStatusHistoryDto
            {
                OrderStatusHistoryId = x.OrderStatusHistoryId,
                OrderId = x.OrderId,
                FromStatus = x.FromStatus,
                ToStatus = x.ToStatus,
                Trigger = x.Trigger,
                ActorType = x.ActorType,
                ActorUserId = x.ActorUserId,
                Reason = x.Reason,
                StateVersion = x.StateVersion,
                IsAdministrativeOverride = x.IsAdministrativeOverride,
                IdempotencyKey = x.IdempotencyKey,
                CorrelationId = x.CorrelationId,
                ExternalReference = x.ExternalReference,
                FailureCode = x.FailureCode,
                CreatedAtUtc = x.CreatedAtUtc
            })
            .ToListAsync(ct);

        return Ok(history);
    }

    [HttpPost("{orderId:int}/transition")]
    public async Task<IActionResult> Transition(int orderId, [FromBody] OrderTransitionRequestDto request, CancellationToken ct)
    {
        var context = BuildAdminContext(request);
        if (request.ToStatus is not null)
            context.Metadata["toStatus"] = request.ToStatus.Value.ToString();

        var result = await _stateMachine.TransitionAsync(orderId, context, ct);
        return Ok(result);
    }

    [HttpPost("{orderId:int}/cancel")]
    public async Task<IActionResult> Cancel(int orderId, [FromBody] OrderCancelRequestDto request, CancellationToken ct)
    {
        var result = await _stateMachine.TransitionAsync(
            orderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.AdminCancellation,
                ActorType = OrderActorType.Admin,
                ActorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                Reason = request.Reason,
                ExpectedStateVersion = request.ExpectedStateVersion,
                IdempotencyKey = request.IdempotencyKey,
                CorrelationId = HttpContext.TraceIdentifier,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
            },
            ct);

        return Ok(result);
    }

    [HttpPost("{orderId:int}/manual-review")]
    public async Task<IActionResult> ManualReview(int orderId, [FromBody] OrderManualReviewRequestDto request, CancellationToken ct)
    {
        var result = await _stateMachine.TransitionAsync(
            orderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.ManualReviewRequested,
                ActorType = OrderActorType.Admin,
                ActorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                Reason = request.Reason,
                ExpectedStateVersion = request.ExpectedStateVersion,
                IdempotencyKey = request.IdempotencyKey,
                CorrelationId = HttpContext.TraceIdentifier,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
            },
            ct);

        return Ok(result);
    }

    [HttpPost("{orderId:int}/manual-review/approve")]
    public async Task<IActionResult> ApproveManualReview(int orderId, [FromBody] OrderManualReviewRequestDto request, CancellationToken ct)
    {
        var result = await _stateMachine.TransitionAsync(orderId, ManualReviewContext(OrderTransitionTrigger.ManualReviewApproved, request), ct);
        return Ok(result);
    }

    [HttpPost("{orderId:int}/manual-review/reject")]
    public async Task<IActionResult> RejectManualReview(int orderId, [FromBody] OrderManualReviewRequestDto request, CancellationToken ct)
    {
        var result = await _stateMachine.TransitionAsync(orderId, ManualReviewContext(OrderTransitionTrigger.ManualReviewRejected, request), ct);
        return Ok(result);
    }

    [HttpPost("{orderId:int}/fulfillment/retry")]
    public async Task<IActionResult> RetryFulfillment(int orderId, [FromBody] OrderManualReviewRequestDto request, CancellationToken ct)
    {
        var result = await _stateMachine.TransitionAsync(
            orderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.FulfillmentRetry,
                ActorType = OrderActorType.Admin,
                ActorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                Reason = request.Reason,
                ExpectedStateVersion = request.ExpectedStateVersion,
                IdempotencyKey = request.IdempotencyKey,
                CorrelationId = HttpContext.TraceIdentifier
            },
            ct);
        return Ok(result);
    }

    [HttpPost("{orderId:int}/refunds")]
    public async Task<IActionResult> CreateRefund(int orderId, [FromBody] OrderRefundRequestDto request, CancellationToken ct)
    {
        var refund = await _stateMachine.RequestRefundAsync(
            orderId,
            new OrderRefundRequest
            {
                Amount = request.Amount,
                Currency = request.Currency,
                Reason = request.Reason,
                ExternalReference = request.ExternalReference,
                IdempotencyKey = request.IdempotencyKey
            },
            new OrderTransitionContext
            {
                ActorType = OrderActorType.Admin,
                ActorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                Reason = request.Reason,
                IdempotencyKey = request.IdempotencyKey,
                ExternalReference = request.ExternalReference,
                CorrelationId = HttpContext.TraceIdentifier
            },
            ct);

        return Ok(MapRefund(refund));
    }

    [HttpGet("{orderId:int}/refunds")]
    public async Task<IActionResult> GetRefunds(int orderId, CancellationToken ct)
    {
        var refunds = await _db.OrderRefunds
            .AsNoTracking()
            .Where(x => x.OrderId == orderId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => new OrderRefundDto
            {
                OrderRefundId = x.OrderRefundId,
                OrderId = x.OrderId,
                Amount = x.Amount,
                Currency = x.Currency,
                Status = x.Status,
                Reason = x.Reason,
                ExternalReference = x.ExternalReference,
                CreatedAtUtc = x.CreatedAtUtc,
                CompletedAtUtc = x.CompletedAtUtc
            })
            .ToListAsync(ct);
        return Ok(refunds);
    }

    [HttpPost("{orderId:int}/refunds/{refundId:long}/complete")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<OrderRefundDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderRefundDto>> CompleteRefund(
        int orderId,
        long refundId,
        [FromBody] CompleteWalletRefundRequestDto request,
        CancellationToken ct)
    {
        var result = await _payments.CompleteRefundAsync(
            orderId,
            refundId,
            request,
            User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "system",
            HttpContext.TraceIdentifier,
            ct);
        return Ok(result);
    }

    private OrderTransitionContext BuildAdminContext(OrderTransitionRequestDto request) =>
        new()
        {
            Trigger = request.IsAdministrativeOverride ? OrderTransitionTrigger.AdministrativeOverride : request.Trigger,
            ActorType = OrderActorType.Admin,
            ActorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
            Reason = request.Reason,
            ExpectedStateVersion = request.ExpectedStateVersion,
            IsAdministrativeOverride = request.IsAdministrativeOverride,
            IdempotencyKey = request.IdempotencyKey,
            CorrelationId = request.CorrelationId ?? HttpContext.TraceIdentifier,
            ExternalReference = request.ExternalReference,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            FailureCode = request.FailureCode,
            Metadata = request.Metadata
        };

    private OrderTransitionContext ManualReviewContext(OrderTransitionTrigger trigger, OrderManualReviewRequestDto request) =>
        new()
        {
            Trigger = trigger,
            ActorType = OrderActorType.Admin,
            ActorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
            Reason = request.Reason,
            ExpectedStateVersion = request.ExpectedStateVersion,
            IdempotencyKey = request.IdempotencyKey,
            CorrelationId = HttpContext.TraceIdentifier,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
        };

    private static OrderTransitionDefinitionDto MapDefinition(Core.Interfaces.Orders.OrderTransitionDefinition definition) =>
        new()
        {
            FromStatus = definition.FromStatus,
            ToStatus = definition.ToStatus,
            Trigger = definition.Trigger,
            AllowedActors = definition.AllowedActors.ToList(),
            RequiresReason = definition.RequiresReason,
            IsSensitive = definition.IsSensitive,
            IsTerminalTransition = definition.IsTerminalTransition
        };

    private static OrderRefundDto MapRefund(Core.Models.Orders.OrderRefund refund) =>
        new()
        {
            OrderRefundId = refund.OrderRefundId,
            OrderId = refund.OrderId,
            Amount = refund.Amount,
            Currency = refund.Currency,
            Status = refund.Status,
            Reason = refund.Reason,
            ExternalReference = refund.ExternalReference,
            CreatedAtUtc = refund.CreatedAtUtc,
            CompletedAtUtc = refund.CompletedAtUtc
        };
}
