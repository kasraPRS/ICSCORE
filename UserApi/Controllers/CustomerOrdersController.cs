using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using UserApi.Core.DTOs.Orders;
using UserApi.Core.Interfaces.Orders;
using UserApi.Core.Models.Orders;
using UserApi.Core.Services.Fulfillment;
using UserApi.Data;
using UserApi.Services.Orders;

namespace UserApi.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class CustomerOrdersController : ControllerBase
{
    private readonly OrderRegistrationService _orders;
    private readonly IOrderStateMachine _stateMachine;
    private readonly ApiDbContext _db;

    public CustomerOrdersController(OrderRegistrationService orders, IOrderStateMachine stateMachine, ApiDbContext db)
    {
        _orders = orders;
        _stateMachine = stateMachine;
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int pageSize = 50,
        [FromQuery] DateTime? beforeCreatedAt = null,
        [FromQuery] int? beforeOrderId = null,
        CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 200);
        var orders = await OrderMapper.LoadSummariesForUserAsync(
            _db,
            GetUserId(),
            pageSize,
            beforeCreatedAt,
            beforeOrderId,
            ct);
        AddNextCursorHeaders(orders);
        return Ok(orders);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCustomerOrderRequestDto request, CancellationToken ct)
    {
        var userId = GetUserId();
        var order = await _orders.CreateAsync(request, userId, ct);
        var response = await OrderMapper.LoadAsync(_db, order.CustomerOrderId, ct);
        return Ok(response);
    }

    [HttpPost("{orderId:int}/refresh-fulfillment-state")]
    public async Task<IActionResult> RefreshState(int orderId, CancellationToken ct)
    {
        var userId = GetUserId();
        var response = await OrderMapper.LoadForUserAsync(_db, orderId, userId, ct);
        if (response is null)
            return NotFound();

        if (string.IsNullOrWhiteSpace(response.FulfillmentTrackingCode))
            return Ok(response);

        var fulfillment = HttpContext.RequestServices.GetRequiredService<IFulfillmentIntegrationService>();
        await fulfillment.RefreshOrderStateAsync(orderId, ct);
        response = await OrderMapper.LoadForUserAsync(_db, orderId, userId, ct);
        return response is null ? NotFound() : Ok(response);
    }

    [HttpGet("{orderId:int}")]
    public async Task<IActionResult> Get(int orderId, CancellationToken ct)
    {
        var response = await OrderMapper.LoadForUserAsync(_db, orderId, GetUserId(), ct);
        return response is null ? NotFound() : Ok(response);
    }

    [HttpPost("{customerOrderId:int}/pay")]
    public async Task<IActionResult> Pay(
        int customerOrderId,
        [FromBody] PayCustomerOrderRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        var userId = GetUserId();
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
            request.IdempotencyKey = idempotencyKey;

        await _orders.PayAsync(customerOrderId, request, userId, ct);
        var response = await OrderMapper.LoadForUserAsync(_db, customerOrderId, userId, ct);
        return response is null ? NotFound() : Ok(response);
    }

    [HttpPost("{orderId:int}/cancel")]
    public async Task<IActionResult> Cancel(int orderId, [FromBody] OrderCancelRequestDto request, CancellationToken ct)
    {
        var userId = GetUserId();
        var order = await _db.CustomerOrders.FindAsync([orderId], ct);
        if (order is null)
            return NotFound();

        if (order.UserId != userId)
            return Forbid();

        var result = await _stateMachine.TransitionAsync(
            orderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.CustomerCancellation,
                ActorType = OrderActorType.Customer,
                ActorUserId = userId,
                Reason = request.Reason,
                ExpectedStateVersion = request.ExpectedStateVersion,
                IdempotencyKey = request.IdempotencyKey,
                CorrelationId = HttpContext.TraceIdentifier,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
            },
            ct);

        return Ok(result);
    }

    private string GetUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new UserApi.Core.Exceptions.BusinessException(UserApi.Core.Errors.AuthErrors.InvalidToken);

    private void AddNextCursorHeaders(IReadOnlyList<OrderSummaryDto> orders)
    {
        var last = orders.LastOrDefault();
        if (last is null)
            return;

        Response.Headers["X-Next-Created-At"] = last.CreatedAt.ToUniversalTime().ToString("O");
        Response.Headers["X-Next-Order-Id"] = last.CustomerOrderId.ToString();
    }
}
