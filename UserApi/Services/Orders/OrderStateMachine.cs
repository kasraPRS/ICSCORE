using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces.Inventory;
using UserApi.Core.Interfaces.Orders;
using UserApi.Core.Models;
using UserApi.Core.Models.Inventory;
using UserApi.Core.Models.Orders;
using UserApi.Data;
using UserApi.Services.Observability;

namespace UserApi.Services.Orders;

public sealed class OrderStateMachine : IOrderStateMachine
{
    private const int MaxFulfillmentRetries = 3;

    private static readonly IReadOnlyList<OrderTransitionDefinition> Definitions =
    [
        D(CustomerOrderStatus.Draft, CustomerOrderStatus.Submitted, OrderTransitionTrigger.CustomerCheckout, [OrderActorType.Customer, OrderActorType.InternalSystem]),
        D(CustomerOrderStatus.Submitted, CustomerOrderStatus.Submitted, OrderTransitionTrigger.PaymentStarted, [OrderActorType.Customer, OrderActorType.PaymentSystem]),
        D(CustomerOrderStatus.Submitted, CustomerOrderStatus.Submitted, OrderTransitionTrigger.PaymentVerified, [OrderActorType.PaymentSystem, OrderActorType.InternalSystem]),
        D(CustomerOrderStatus.Submitted, CustomerOrderStatus.Submitted, OrderTransitionTrigger.PaymentCallback, [OrderActorType.PaymentSystem]),
        D(CustomerOrderStatus.Submitted, CustomerOrderStatus.Cancelled, OrderTransitionTrigger.PaymentFailed, [OrderActorType.PaymentSystem], requiresReason: true, terminal: true, sensitive: true),
        D(CustomerOrderStatus.Submitted, CustomerOrderStatus.Processing, OrderTransitionTrigger.InternalOrderRegistered, [OrderActorType.InternalSystem]),
        D(CustomerOrderStatus.Submitted, CustomerOrderStatus.SentToFulfillment, OrderTransitionTrigger.FulfillmentAccepted, [OrderActorType.FulfillmentSystem, OrderActorType.InternalSystem]),
        D(CustomerOrderStatus.SentToFulfillment, CustomerOrderStatus.Processing, OrderTransitionTrigger.FulfillmentProcessing, [OrderActorType.FulfillmentSystem, OrderActorType.InternalSystem]),
        D(CustomerOrderStatus.Processing, CustomerOrderStatus.Delivering, OrderTransitionTrigger.FulfillmentProcessing, [OrderActorType.FulfillmentSystem]),
        D(CustomerOrderStatus.SentToFulfillment, CustomerOrderStatus.Delivered, OrderTransitionTrigger.FulfillmentCompleted, [OrderActorType.FulfillmentSystem]),
        D(CustomerOrderStatus.Processing, CustomerOrderStatus.Delivered, OrderTransitionTrigger.FulfillmentCompleted, [OrderActorType.FulfillmentSystem]),
        D(CustomerOrderStatus.Delivering, CustomerOrderStatus.Delivered, OrderTransitionTrigger.FulfillmentCompleted, [OrderActorType.FulfillmentSystem], terminal: true),
        D(CustomerOrderStatus.SentToFulfillment, CustomerOrderStatus.Failed, OrderTransitionTrigger.FulfillmentFailed, [OrderActorType.FulfillmentSystem], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Processing, CustomerOrderStatus.Failed, OrderTransitionTrigger.FulfillmentFailed, [OrderActorType.FulfillmentSystem], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Delivering, CustomerOrderStatus.Failed, OrderTransitionTrigger.FulfillmentFailed, [OrderActorType.FulfillmentSystem], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Failed, CustomerOrderStatus.SentToFulfillment, OrderTransitionTrigger.FulfillmentRetry, [OrderActorType.Admin], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Draft, CustomerOrderStatus.Cancelled, OrderTransitionTrigger.CustomerCancellation, [OrderActorType.Customer], requiresReason: true, terminal: true, sensitive: true),
        D(CustomerOrderStatus.Submitted, CustomerOrderStatus.Cancelled, OrderTransitionTrigger.CustomerCancellation, [OrderActorType.Customer], requiresReason: true, terminal: true, sensitive: true),
        D(CustomerOrderStatus.Draft, CustomerOrderStatus.Cancelled, OrderTransitionTrigger.AdminCancellation, [OrderActorType.Admin], requiresReason: true, terminal: true, sensitive: true),
        D(CustomerOrderStatus.Submitted, CustomerOrderStatus.Cancelled, OrderTransitionTrigger.AdminCancellation, [OrderActorType.Admin], requiresReason: true, terminal: true, sensitive: true),
        D(CustomerOrderStatus.Draft, CustomerOrderStatus.Expired, OrderTransitionTrigger.OrderExpired, [OrderActorType.BackgroundJob], requiresReason: true, terminal: true, sensitive: true),
        D(CustomerOrderStatus.Submitted, CustomerOrderStatus.Expired, OrderTransitionTrigger.OrderExpired, [OrderActorType.BackgroundJob], requiresReason: true, terminal: true, sensitive: true),
        D(CustomerOrderStatus.Submitted, CustomerOrderStatus.ManualReview, OrderTransitionTrigger.ManualReviewRequested, [OrderActorType.Admin, OrderActorType.InternalSystem], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.SentToFulfillment, CustomerOrderStatus.ManualReview, OrderTransitionTrigger.ManualReviewRequested, [OrderActorType.Admin, OrderActorType.InternalSystem], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Processing, CustomerOrderStatus.ManualReview, OrderTransitionTrigger.ManualReviewRequested, [OrderActorType.Admin, OrderActorType.InternalSystem], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Failed, CustomerOrderStatus.ManualReview, OrderTransitionTrigger.ManualReviewRequested, [OrderActorType.Admin, OrderActorType.InternalSystem], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.ManualReview, CustomerOrderStatus.Submitted, OrderTransitionTrigger.ManualReviewApproved, [OrderActorType.Admin], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.ManualReview, CustomerOrderStatus.Cancelled, OrderTransitionTrigger.ManualReviewRejected, [OrderActorType.Admin], requiresReason: true, terminal: true, sensitive: true),
        D(CustomerOrderStatus.Submitted, CustomerOrderStatus.ManualReview, OrderTransitionTrigger.RefundRequested, [OrderActorType.Admin], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.SentToFulfillment, CustomerOrderStatus.ManualReview, OrderTransitionTrigger.RefundRequested, [OrderActorType.Admin], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Processing, CustomerOrderStatus.ManualReview, OrderTransitionTrigger.RefundRequested, [OrderActorType.Admin], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Delivering, CustomerOrderStatus.ManualReview, OrderTransitionTrigger.RefundRequested, [OrderActorType.Admin], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Delivered, CustomerOrderStatus.ManualReview, OrderTransitionTrigger.RefundRequested, [OrderActorType.Admin], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Failed, CustomerOrderStatus.ManualReview, OrderTransitionTrigger.RefundRequested, [OrderActorType.Admin], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.ManualReview, CustomerOrderStatus.ManualReview, OrderTransitionTrigger.RefundRequested, [OrderActorType.Admin], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Cancelled, CustomerOrderStatus.Cancelled, OrderTransitionTrigger.RefundRequested, [OrderActorType.Admin], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Submitted, CustomerOrderStatus.Submitted, OrderTransitionTrigger.RefundCompleted, [OrderActorType.InternalSystem, OrderActorType.PaymentSystem], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.SentToFulfillment, CustomerOrderStatus.SentToFulfillment, OrderTransitionTrigger.RefundCompleted, [OrderActorType.InternalSystem, OrderActorType.PaymentSystem], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Processing, CustomerOrderStatus.Processing, OrderTransitionTrigger.RefundCompleted, [OrderActorType.InternalSystem, OrderActorType.PaymentSystem], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Delivering, CustomerOrderStatus.Delivering, OrderTransitionTrigger.RefundCompleted, [OrderActorType.InternalSystem, OrderActorType.PaymentSystem], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Delivered, CustomerOrderStatus.Delivered, OrderTransitionTrigger.RefundCompleted, [OrderActorType.InternalSystem, OrderActorType.PaymentSystem], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.ManualReview, CustomerOrderStatus.ManualReview, OrderTransitionTrigger.RefundCompleted, [OrderActorType.InternalSystem, OrderActorType.PaymentSystem], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Failed, CustomerOrderStatus.Failed, OrderTransitionTrigger.RefundCompleted, [OrderActorType.InternalSystem, OrderActorType.PaymentSystem], requiresReason: true, sensitive: true),
        D(CustomerOrderStatus.Cancelled, CustomerOrderStatus.Cancelled, OrderTransitionTrigger.RefundCompleted, [OrderActorType.InternalSystem, OrderActorType.PaymentSystem], requiresReason: true, sensitive: true),
    ];

    private readonly ApiDbContext _db;
    private readonly IInventoryReservationService _inventoryReservations;
    private readonly ILogger<OrderStateMachine> _logger;
    private readonly OperationalTelemetry? _telemetry;

    public OrderStateMachine(
        ApiDbContext db,
        IInventoryReservationService inventoryReservations,
        ILogger<OrderStateMachine> logger,
        OperationalTelemetry? telemetry = null)
    {
        _db = db;
        _inventoryReservations = inventoryReservations;
        _logger = logger;
        _telemetry = telemetry;
    }

    public IReadOnlyList<OrderTransitionDefinition> GetDefinitions() => Definitions;

    public IReadOnlyList<OrderTransitionDefinition> GetAllowedTransitions(
        CustomerOrder order,
        OrderActorType actorType) =>
        Definitions
            .Where(x => x.FromStatus == order.Status && x.AllowedActors.Contains(actorType))
            .Where(x => GuardAllows(order, x.Trigger))
            .ToList();

    public async Task<OrderTransitionResult> TransitionAsync(
        int orderId,
        OrderTransitionContext context,
        CancellationToken ct = default)
    {
        var stopwatch = Stopwatch.StartNew();
        context.CorrelationId = Trim(
            context.CorrelationId
            ?? Activity.Current?.TraceId.ToString()
            ?? context.IdempotencyKey
            ?? Guid.NewGuid().ToString("N"),
            160);
        var ownsTransaction = _db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var order = await LoadOrderForUpdateAsync(orderId, ct);
            if (order is null)
                throw new BusinessException(OrderErrors.NotFound);

            if (!string.IsNullOrWhiteSpace(context.IdempotencyKey))
            {
                var replay = await TryReplayIdempotentAsync(order, context, ct);
                if (replay is not null)
                {
                    if (ownsTransaction && transaction is not null)
                        await transaction.CommitAsync(ct);

                    return replay;
                }
            }

            if (context.ExpectedStateVersion is not null &&
                context.ExpectedStateVersion.Value != order.StateVersion)
            {
                throw new BusinessException(OrderErrors.StateVersionConflict);
            }

            var definition = ResolveDefinition(order, context);
            ValidateGuard(order, context, definition);

            if (context.Trigger == OrderTransitionTrigger.InternalOrderRegistered)
            {
                var reservation = await _inventoryReservations.GetByOrderAsync(
                    order.CustomerOrderId, order.UserId, requireOwnership: false, ct);

                if (reservation?.Status != InventoryReservationStatus.Captured)
                    throw new BusinessException(InventoryReservationErrors.InvalidState);
            }

            var previousStatus = order.Status;
            var paymentBefore = order.PaymentStatus;
            var fulfillmentBefore = order.FulfillmentState;

            ApplyTransition(order, definition, context);
            order.StateVersion++;
            order.CurrentStateChangedAtUtc = DateTime.UtcNow;

            var history = new OrderStatusHistory
            {
                OrderId = order.CustomerOrderId,
                FromStatus = previousStatus,
                ToStatus = order.Status,
                Trigger = context.Trigger,
                ActorType = context.ActorType,
                ActorUserId = Trim(context.ActorUserId, 450),
                Reason = Trim(context.Reason, 500),
                StateVersion = order.StateVersion,
                IsAdministrativeOverride = context.IsAdministrativeOverride,
                IdempotencyKey = Trim(context.IdempotencyKey, 160),
                CorrelationId = Trim(context.CorrelationId, 160),
                ExternalReference = Trim(context.ExternalReference, 160),
                MetadataJson = context.Metadata.Count == 0 ? null : JsonSerializer.Serialize(context.Metadata),
                PaymentStatusBefore = paymentBefore,
                PaymentStatusAfter = order.PaymentStatus,
                FulfillmentStatusBefore = fulfillmentBefore,
                FulfillmentStatusAfter = order.FulfillmentState,
                IpAddress = Trim(context.IpAddress, 80),
                FailureCode = Trim(context.FailureCode, 80),
                CreatedAtUtc = DateTime.UtcNow
            };
            _db.OrderStatusHistories.Add(history);

            await _db.SaveChangesAsync(ct);
            await ApplySideEffectsAsync(order, context, ct);
            await _db.SaveChangesAsync(ct);

            if (ownsTransaction && transaction is not null)
                await transaction.CommitAsync(ct);

            _logger.LogInformation(
                "OrderTransitionSucceeded OrderId={OrderId} FromStatus={FromStatus} ToStatus={ToStatus} Trigger={Trigger} ActorType={ActorType} ActorUserId={ActorUserId} StateVersion={StateVersion} CorrelationId={CorrelationId} IdempotencyKey={IdempotencyKey} Result={Result} DurationMs={DurationMs}",
                order.CustomerOrderId,
                previousStatus,
                order.Status,
                context.Trigger,
                context.ActorType,
                context.ActorUserId,
                order.StateVersion,
                context.CorrelationId,
                context.IdempotencyKey,
                "Succeeded",
                stopwatch.ElapsedMilliseconds);
            _telemetry?.RecordOrderTransition(stopwatch.Elapsed.TotalMilliseconds, succeeded: true);

            return new OrderTransitionResult
            {
                OrderId = order.CustomerOrderId,
                FromStatus = previousStatus,
                ToStatus = order.Status,
                StateVersion = order.StateVersion,
                HistoryId = history.OrderStatusHistoryId
            };
        }
        catch (BusinessException)
        {
            _telemetry?.RecordOrderTransition(stopwatch.Elapsed.TotalMilliseconds, succeeded: false);
            throw;
        }
        catch (Exception ex) when (ex is not BusinessException)
        {
            _telemetry?.RecordOrderTransition(stopwatch.Elapsed.TotalMilliseconds, succeeded: false);
            _logger.LogError(ex, "OrderTransitionFailed OrderId={OrderId} Trigger={Trigger} ActorType={ActorType} FailureCode={FailureCode} DurationMs={DurationMs}",
                orderId,
                context.Trigger,
                context.ActorType,
                context.FailureCode,
                stopwatch.ElapsedMilliseconds);
            throw;
        }
    }

    public async Task<OrderRefund> RequestRefundAsync(
        int orderId,
        OrderRefundRequest request,
        OrderTransitionContext context,
        CancellationToken ct = default)
    {
        if (request.Amount <= 0)
            throw new BusinessException(OrderErrors.RefundAmountInvalid);

        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new BusinessException(OrderErrors.ReasonRequired);

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey) ||
            request.IdempotencyKey.Trim().Length is < 8 or > 160)
        {
            throw new BusinessException(PaymentErrors.IdempotencyKeyInvalid);
        }

        request.IdempotencyKey = request.IdempotencyKey.Trim();
        context.Trigger = OrderTransitionTrigger.RefundRequested;
        context.Reason ??= request.Reason;
        context.IdempotencyKey ??= request.IdempotencyKey;
        context.ExternalReference ??= request.ExternalReference;

        var ownsTransaction = _db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction ? await _db.Database.BeginTransactionAsync(ct) : null;

        var order = await LoadOrderForUpdateAsync(orderId, ct);
        if (order is null)
            throw new BusinessException(OrderErrors.NotFound);

        if (!IsRefundablePaymentStatus(order.PaymentStatus))
            throw new BusinessException(OrderErrors.PaymentNotConfirmed);

        var normalizedCurrency = string.IsNullOrWhiteSpace(request.Currency)
            ? "IRR"
            : request.Currency.Trim().ToUpperInvariant();
        var payment = await _db.PaymentTransactions
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.OrderId == orderId, ct);
        var paidAmount = payment?.Amount ?? order.TotalAmount;
        var paidCurrency = payment?.Currency ?? order.Currency;
        if (!string.Equals(paidCurrency, normalizedCurrency, StringComparison.OrdinalIgnoreCase))
            throw new BusinessException(OrderErrors.PaymentCurrencyMismatch);

        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var existing = await _db.OrderRefunds
                .FirstOrDefaultAsync(x => x.OrderId == orderId && x.IdempotencyKey == request.IdempotencyKey, ct);
            if (existing is not null)
            {
                if (existing.Amount != request.Amount ||
                    !string.Equals(existing.Currency, normalizedCurrency, StringComparison.OrdinalIgnoreCase))
                    throw new BusinessException(OrderErrors.IdempotencyConflict);

                return existing;
            }
        }

        var completedOrOpen = await _db.OrderRefunds
            .Where(x => x.OrderId == orderId && x.Status != OrderRefundStatus.Failed && x.Status != OrderRefundStatus.Cancelled)
            .SumAsync(x => x.Amount, ct);

        if (completedOrOpen + request.Amount > paidAmount)
            throw new BusinessException(OrderErrors.RefundExceedsPaidAmount);

        var refund = new OrderRefund
        {
            OrderId = orderId,
            PaymentTransactionId = payment?.PaymentTransactionId
                ?? throw new BusinessException(PaymentErrors.NotFound),
            Amount = request.Amount,
            Currency = normalizedCurrency,
            Status = OrderRefundStatus.Requested,
            Reason = Trim(request.Reason, 500),
            ActorUserId = Trim(context.ActorUserId, 450),
            IdempotencyKey = Trim(request.IdempotencyKey, 160),
            ExternalReference = Trim(request.ExternalReference, 160),
            CreatedAtUtc = DateTime.UtcNow
        };
        _db.OrderRefunds.Add(refund);

        if (order.Status is not (CustomerOrderStatus.ManualReview or CustomerOrderStatus.Cancelled))
            await TransitionAsync(orderId, context, ct);
        else
            await _db.SaveChangesAsync(ct);

        if (ownsTransaction && transaction is not null)
            await transaction.CommitAsync(ct);

        return refund;
    }

    private static bool IsRefundablePaymentStatus(string? paymentStatus) =>
        string.Equals(paymentStatus, "Paid", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(paymentStatus, "PartiallyRefunded", StringComparison.OrdinalIgnoreCase);

    private static OrderTransitionDefinition D(
        CustomerOrderStatus from,
        CustomerOrderStatus to,
        OrderTransitionTrigger trigger,
        OrderActorType[] actors,
        bool requiresReason = false,
        bool terminal = false,
        bool sensitive = false,
        bool overrideAllowed = false) =>
        new(from, to, trigger, actors.ToHashSet(), requiresReason, terminal, sensitive, overrideAllowed);

    private async Task<CustomerOrder?> LoadOrderForUpdateAsync(int orderId, CancellationToken ct) =>
        await _db.CustomerOrders
            .FromSqlInterpolated($"""
                SELECT *
                FROM "CustomerOrders"
                WHERE "CustomerOrderId" = {orderId}
                FOR UPDATE
                """)
            .FirstOrDefaultAsync(ct);

    private async Task<OrderTransitionResult?> TryReplayIdempotentAsync(
        CustomerOrder order,
        OrderTransitionContext context,
        CancellationToken ct)
    {
        var existing = await _db.OrderStatusHistories
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.OrderId == order.CustomerOrderId &&
                x.IdempotencyKey == context.IdempotencyKey,
                ct);

        if (existing is null)
            return null;

        if (existing.Trigger != context.Trigger ||
            existing.ActorType != context.ActorType ||
            existing.ExternalReference != Trim(context.ExternalReference, 160))
        {
            throw new BusinessException(OrderErrors.IdempotencyConflict);
        }

        return new OrderTransitionResult
        {
            OrderId = order.CustomerOrderId,
            FromStatus = existing.FromStatus,
            ToStatus = existing.ToStatus,
            StateVersion = existing.StateVersion,
            IsIdempotentReplay = true,
            HistoryId = existing.OrderStatusHistoryId
        };
    }

    private static OrderTransitionDefinition ResolveDefinition(CustomerOrder order, OrderTransitionContext context)
    {
        if (context.IsAdministrativeOverride)
        {
            if (context.ActorType != OrderActorType.Admin)
                throw new BusinessException(OrderErrors.ActorNotAllowed);

            if (string.IsNullOrWhiteSpace(context.Reason))
                throw new BusinessException(OrderErrors.ReasonRequired);

            if (!context.Metadata.TryGetValue("toStatus", out var rawToStatus) ||
                !Enum.TryParse<CustomerOrderStatus>(rawToStatus, ignoreCase: true, out var toStatus))
            {
                throw new BusinessException(OrderErrors.TransitionNotAllowed);
            }

            if (!IsAllowedAdministrativeOverride(order.Status, toStatus))
                throw new BusinessException(OrderErrors.TransitionNotAllowed);

            return new OrderTransitionDefinition(
                order.Status,
                toStatus,
                OrderTransitionTrigger.AdministrativeOverride,
                new HashSet<OrderActorType> { OrderActorType.Admin },
                RequiresReason: true,
                IsTerminalTransition: IsTerminal(toStatus),
                IsSensitive: true,
                AllowsAdministrativeOverride: true);
        }

        var definition = Definitions.FirstOrDefault(x =>
            x.FromStatus == order.Status &&
            x.Trigger == context.Trigger);

        if (definition is null)
            throw new BusinessException(OrderErrors.TransitionNotAllowed);

        if (!definition.AllowedActors.Contains(context.ActorType))
            throw new BusinessException(OrderErrors.ActorNotAllowed);

        if (definition.RequiresReason && string.IsNullOrWhiteSpace(context.Reason))
            throw new BusinessException(OrderErrors.ReasonRequired);

        return definition;
    }

    private static bool GuardAllows(CustomerOrder order, OrderTransitionTrigger trigger)
    {
        if ((order.Status is CustomerOrderStatus.Delivered or CustomerOrderStatus.Cancelled or CustomerOrderStatus.Expired) &&
            !IsRefundTrigger(trigger))
            return false;

        return trigger switch
        {
            OrderTransitionTrigger.OrderExpired => !string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase),
            OrderTransitionTrigger.PaymentVerified => !string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase),
            OrderTransitionTrigger.FulfillmentRetry => order.FulfillmentRetryCount < MaxFulfillmentRetries,
            _ => true
        };
    }

    private static void ValidateGuard(
        CustomerOrder order,
        OrderTransitionContext context,
        OrderTransitionDefinition definition)
    {
        if (order.Status == CustomerOrderStatus.Cancelled && !IsRefundTrigger(context.Trigger))
            throw new BusinessException(OrderErrors.AlreadyCancelled);

        if (order.Status == CustomerOrderStatus.Expired)
            throw new BusinessException(OrderErrors.AlreadyExpired);

        if (order.Status == CustomerOrderStatus.Delivered &&
            !context.IsAdministrativeOverride &&
            !IsRefundTrigger(context.Trigger))
            throw new BusinessException(OrderErrors.TransitionNotAllowed);

        if (context.Trigger is OrderTransitionTrigger.PaymentVerified or OrderTransitionTrigger.PaymentCallback)
        {
            if (!context.Metadata.TryGetValue("amount", out var rawAmount) ||
                !decimal.TryParse(rawAmount, out var paidAmount) ||
                paidAmount != order.TotalAmount ||
                string.IsNullOrWhiteSpace(context.ExternalReference))
            {
                throw new BusinessException(OrderErrors.PaymentNotConfirmed);
            }
        }

        if (context.Trigger == OrderTransitionTrigger.InternalOrderRegistered)
        {
            if (!string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
                throw new BusinessException(OrderErrors.PaymentNotConfirmed);

            if (!string.IsNullOrWhiteSpace(order.FulfillmentTrackingCode))
                throw new BusinessException(OrderErrors.TransitionNotAllowed);
        }

        if (context.Trigger == OrderTransitionTrigger.RefundCompleted &&
            (!context.Metadata.TryGetValue("paymentStatus", out var paymentStatus) ||
             paymentStatus is not ("PartiallyRefunded" or "Refunded")))
        {
            throw new BusinessException(OrderErrors.TransitionNotAllowed);
        }

        if (context.Trigger is OrderTransitionTrigger.CustomerCancellation or OrderTransitionTrigger.AdminCancellation &&
            string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessException(OrderErrors.ManualReviewRequired);
        }

        if (context.Trigger == OrderTransitionTrigger.FulfillmentRetry &&
            order.FulfillmentRetryCount >= MaxFulfillmentRetries)
        {
            throw new BusinessException(OrderErrors.FulfillmentRetryNotAllowed);
        }

        if (!context.IsAdministrativeOverride && !GuardAllows(order, context.Trigger))
            throw new BusinessException(OrderErrors.TransitionNotAllowed);

        if (definition.ToStatus == CustomerOrderStatus.Delivered &&
            !string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessException(OrderErrors.PaymentNotConfirmed);
        }
    }

    private static void ApplyTransition(
        CustomerOrder order,
        OrderTransitionDefinition definition,
        OrderTransitionContext context)
    {
        var now = DateTime.UtcNow;
        order.Status = definition.ToStatus;

        switch (context.Trigger)
        {
            case OrderTransitionTrigger.PaymentVerified:
            case OrderTransitionTrigger.PaymentCallback:
                order.PaymentStatus = "Paid";
                order.PaymentTransactionId = context.ExternalReference;
                order.PaidAt ??= now;
                break;

            case OrderTransitionTrigger.PaymentFailed:
                order.PaymentStatus = "Failed";
                order.CancelledAtUtc = now;
                order.CancellationReason = context.Reason;
                break;

            case OrderTransitionTrigger.RefundCompleted:
                order.PaymentStatus = context.Metadata["paymentStatus"]!;
                break;

            case OrderTransitionTrigger.CustomerCancellation:
            case OrderTransitionTrigger.AdminCancellation:
            case OrderTransitionTrigger.ManualReviewRejected:
                order.CancelledAtUtc = now;
                order.CancellationReason = context.Reason;
                break;

            case OrderTransitionTrigger.OrderExpired:
                order.ExpiredAtUtc = now;
                break;

            case OrderTransitionTrigger.ManualReviewRequested:
            case OrderTransitionTrigger.RefundRequested:
                order.ManualReviewReason = context.Reason;
                break;

            case OrderTransitionTrigger.ManualReviewApproved:
                order.ManualReviewReason = null;
                break;

            case OrderTransitionTrigger.FulfillmentAccepted:
                order.FulfillmentTrackingCode = context.ExternalReference ?? order.FulfillmentTrackingCode;
                order.SentToFulfillmentAt ??= now;
                order.FulfillmentState = context.Metadata.GetValueOrDefault("fulfillmentState") ?? "INSERTED";
                order.FulfillmentStatePersian = context.Metadata.GetValueOrDefault("fulfillmentStatePersian") ?? order.FulfillmentStatePersian;
                break;

            case OrderTransitionTrigger.FulfillmentProcessing:
                order.FulfillmentState = context.Metadata.GetValueOrDefault("fulfillmentState") ?? "PROCESSING";
                order.FulfillmentStatePersian = context.Metadata.GetValueOrDefault("fulfillmentStatePersian") ?? order.FulfillmentStatePersian;
                break;

            case OrderTransitionTrigger.FulfillmentCompleted:
                order.FulfillmentState = context.Metadata.GetValueOrDefault("fulfillmentState") ?? "DELIVERED";
                order.FulfillmentStatePersian = context.Metadata.GetValueOrDefault("fulfillmentStatePersian") ?? order.FulfillmentStatePersian;
                break;

            case OrderTransitionTrigger.FulfillmentFailed:
                order.FulfillmentState = context.Metadata.GetValueOrDefault("fulfillmentState") ?? "FAILED";
                order.LastFulfillmentFailureCode = context.FailureCode;
                order.LastFulfillmentFailureReason = context.Reason;
                break;

            case OrderTransitionTrigger.FulfillmentRetry:
                order.FulfillmentRetryCount++;
                order.LastFulfillmentFailureCode = null;
                order.LastFulfillmentFailureReason = null;
                order.FulfillmentState = "RETRY_REQUESTED";
                break;
        }
    }

    private async Task ApplySideEffectsAsync(
        CustomerOrder order,
        OrderTransitionContext context,
        CancellationToken ct)
    {
        if (context.Trigger is OrderTransitionTrigger.PaymentVerified or OrderTransitionTrigger.PaymentCallback)
        {
            await _inventoryReservations.CaptureForPaidOrderAsync(
                order.CustomerOrderId,
                order.PaymentTransactionId!,
                ct);
            return;
        }

        if (context.Trigger is OrderTransitionTrigger.CustomerCancellation or OrderTransitionTrigger.AdminCancellation or OrderTransitionTrigger.OrderExpired or OrderTransitionTrigger.PaymentFailed)
        {
            var reservation = await _inventoryReservations.GetByOrderAsync(
                order.CustomerOrderId,
                order.UserId,
                requireOwnership: false,
                ct);

            if (reservation is not null && reservation.Status == InventoryReservationStatus.Active)
            {
                await _inventoryReservations.ReleaseAsync(
                    reservation.InventoryReservationId,
                    context.Trigger.ToString(),
                    order.UserId,
                    requireOwnership: false,
                    ct);
            }

            await ReleaseDeliveryReservationsForOrderAsync(order.CustomerOrderId, ct);
        }
    }

    private async Task ReleaseDeliveryReservationsForOrderAsync(int orderId, CancellationToken ct)
    {
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            WITH active AS (
                SELECT
                    r."DeliverySlotReservationId",
                    r."DeliveryDaySlotId"
                FROM "DeliverySlotReservations" AS r
                WHERE r."CustomerOrderId" = {orderId}
                  AND r."Status" IN (1, 2)
                ORDER BY r."DeliverySlotReservationId"
                FOR UPDATE
            ),
            released AS (
                UPDATE "DeliverySlotReservations" AS r
                SET "Status" = 3,
                    "HoldExpiresAt" = NULL,
                    "ReleasedAt" = CURRENT_TIMESTAMP
                FROM active AS a
                WHERE r."DeliverySlotReservationId" = a."DeliverySlotReservationId"
                  AND r."Status" IN (1, 2)
                RETURNING r."DeliveryDaySlotId"
            ),
            released_counts AS (
                SELECT "DeliveryDaySlotId", COUNT(*)::integer AS "ReleasedCount"
                FROM released
                GROUP BY "DeliveryDaySlotId"
            )
            UPDATE "DeliveryDaySlots" AS s
            SET "ReservedCount" = s."ReservedCount" - c."ReleasedCount"
            FROM released_counts AS c
            WHERE s."DeliveryDaySlotId" = c."DeliveryDaySlotId";
            """,
            ct);
    }

    private static bool IsTerminal(CustomerOrderStatus status) =>
        status is CustomerOrderStatus.Delivered or CustomerOrderStatus.Cancelled or CustomerOrderStatus.Expired;

    private static bool IsRefundTrigger(OrderTransitionTrigger trigger) =>
        trigger is OrderTransitionTrigger.RefundRequested
            or OrderTransitionTrigger.RefundCompleted
            or OrderTransitionTrigger.RefundFailed;

    private static bool IsAllowedAdministrativeOverride(
        CustomerOrderStatus fromStatus,
        CustomerOrderStatus toStatus)
    {
        if (fromStatus == toStatus)
            return false;

        if (fromStatus == CustomerOrderStatus.Delivered &&
            toStatus is not CustomerOrderStatus.ManualReview)
        {
            return false;
        }

        if (toStatus == CustomerOrderStatus.Delivered)
            return false;

        return toStatus is
            CustomerOrderStatus.Submitted or
            CustomerOrderStatus.ManualReview or
            CustomerOrderStatus.Failed or
            CustomerOrderStatus.Cancelled;
    }

    private static string? Trim(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
