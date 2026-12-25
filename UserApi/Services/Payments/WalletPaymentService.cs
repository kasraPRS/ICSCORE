using Microsoft.EntityFrameworkCore;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces.Payments;
using UserApi.Core.Interfaces.Outbox;
using UserApi.Core.Interfaces.Orders;
using UserApi.Core.DTOs.Orders;
using UserApi.Core.Models.DTOs.Payments;
using UserApi.Core.Models.Orders;
using UserApi.Core.Models.Payments;
using UserApi.Data;
using UserApi.Services.Observability;

namespace UserApi.Services.Payments;

public sealed class WalletPaymentService(
    ApiDbContext db,
    IOutboxWriter outboxWriter,
    IOrderStateMachine orderStateMachine,
    OperationalTelemetry? telemetry = null) : IWalletPaymentService
{
    public async Task<PaymentTransactionResponseDto> GetForUserAsync(
        Guid paymentTransactionId,
        string userId,
        CancellationToken ct = default)
    {
        var payment = await db.PaymentTransactions
            .AsNoTracking()
            .Where(candidate =>
                candidate.PaymentTransactionId == paymentTransactionId &&
                candidate.UserId == userId)
            .Select(candidate => new PaymentTransactionResponseDto(
                candidate.PaymentTransactionId,
                candidate.PaymentIntentId,
                candidate.PaymentAttemptId,
                candidate.OrderId,
                candidate.Method,
                candidate.Status,
                candidate.Amount,
                candidate.RefundedAmount,
                candidate.Currency,
                candidate.ProviderReference,
                candidate.CreatedAtUtc,
                candidate.VerifiedAtUtc))
            .SingleOrDefaultAsync(ct);

        return payment ?? throw new BusinessException(PaymentErrors.NotFound);
    }

    public async Task<PaymentTransactionResponseDto> VerifyForUserAsync(
        Guid paymentTransactionId,
        string userId,
        CancellationToken ct = default)
    {
        var payment = await GetForUserAsync(paymentTransactionId, userId, ct);
        if (payment.Status is PaymentTransactionStatus.Pending or PaymentTransactionStatus.Failed)
            throw new BusinessException(PaymentErrors.NotVerified);

        return payment;
    }

    public async Task<OrderRefundDto> CompleteRefundAsync(
        int orderId,
        long refundId,
        CompleteWalletRefundRequestDto request,
        string actorUserId,
        string? correlationId,
        CancellationToken ct = default)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        using var activity = telemetry?.StartActivity("payment.refund.complete");
        var idempotencyKey = request.IdempotencyKey?.Trim();
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 160)
            throw new BusinessException(PaymentErrors.IdempotencyKeyInvalid);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var order = await db.CustomerOrders
            .FromSqlInterpolated($"""
                SELECT *
                FROM "CustomerOrders"
                WHERE "CustomerOrderId" = {orderId}
                FOR UPDATE
                """)
            .SingleOrDefaultAsync(ct);

        if (order is null)
            throw new BusinessException(OrderErrors.NotFound);

        var refund = await db.OrderRefunds
            .FromSqlInterpolated($"""
                SELECT *
                FROM "OrderRefunds"
                WHERE "OrderRefundId" = {refundId}
                  AND "OrderId" = {orderId}
                FOR UPDATE
                """)
            .SingleOrDefaultAsync(ct);

        if (refund is null)
            throw new BusinessException(PaymentErrors.RefundNotFound);

        if (refund.Status == OrderRefundStatus.Completed)
        {
            if (!string.Equals(
                    refund.CompletionIdempotencyKey,
                    idempotencyKey,
                    StringComparison.Ordinal))
            {
                throw new BusinessException(OrderErrors.IdempotencyConflict);
            }

            await transaction.CommitAsync(ct);
            return Map(refund);
        }

        if (refund.Status is not (OrderRefundStatus.Requested or OrderRefundStatus.Processing))
            throw new BusinessException(PaymentErrors.RefundStateInvalid);

        var payment = await db.PaymentTransactions
            .FromSqlInterpolated($"""
                SELECT p.*, p.xmin AS xmin
                FROM "PaymentTransactions"
                AS p
                WHERE p."OrderId" = {orderId}
                FOR UPDATE
                """)
            .SingleOrDefaultAsync(ct);

        if (payment is null ||
            payment.Status is PaymentTransactionStatus.Pending or PaymentTransactionStatus.Failed)
            throw new BusinessException(PaymentErrors.NotFound);

        if (!string.Equals(payment.Currency, refund.Currency, StringComparison.OrdinalIgnoreCase))
            throw new BusinessException(PaymentErrors.CurrencyMismatch);

        if (payment.RefundedAmount + refund.Amount > payment.Amount)
            throw new BusinessException(OrderErrors.RefundExceedsPaidAmount);

        var walletExists = await db.Wallets.AnyAsync(
            wallet =>
                wallet.Id == payment.WalletId &&
                wallet.UserId == payment.UserId,
            ct);
        if (!walletExists)
            throw new BusinessException(WalletErrors.NotFound);

        refund.Status = OrderRefundStatus.Completed;
        refund.CompletedAtUtc = DateTime.UtcNow;
        refund.CompletionIdempotencyKey = idempotencyKey;
        refund.PaymentTransactionId = payment.PaymentTransactionId;
        refund.ExternalReference = string.IsNullOrWhiteSpace(request.ExternalReference)
            ? refund.ExternalReference
            : request.ExternalReference.Trim();
        refund.ActorUserId = actorUserId;

        var refundedAmountAfter = payment.RefundedAmount + refund.Amount;
        var orderPaymentStatus = refundedAmountAfter == payment.Amount
            ? "Refunded"
            : "PartiallyRefunded";

        await db.SaveChangesAsync(ct);
        await db.Entry(payment).ReloadAsync(ct);
        await db.Entry(refund).ReloadAsync(ct);

        db.WalletLedgerEntries.Add(new WalletLedgerEntry
        {
            WalletId = payment.WalletId,
            UserId = payment.UserId,
            PaymentTransactionId = payment.PaymentTransactionId,
            OrderRefundId = refund.OrderRefundId,
            Direction = WalletLedgerDirection.Credit,
            Amount = refund.Amount,
            BalanceAfter = 0,
            Currency = payment.Currency,
            EntryType = "Refund",
            ReferenceType = nameof(OrderRefund),
            ReferenceId = refund.OrderRefundId.ToString(),
            IdempotencyKey = $"refund:{refund.OrderRefundId}:complete:{idempotencyKey}",
            CorrelationId = correlationId,
            CreatedAtUtc = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);

        await orderStateMachine.TransitionAsync(
            order.CustomerOrderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.RefundCompleted,
                ActorType = OrderActorType.InternalSystem,
                ActorUserId = actorUserId,
                Reason = refund.Reason ?? "Refund completed.",
                IdempotencyKey = $"refund:{refund.OrderRefundId}:completed",
                CorrelationId = correlationId,
                ExternalReference = refund.ExternalReference,
                Metadata =
                {
                    ["paymentStatus"] = orderPaymentStatus,
                    ["refundId"] = refund.OrderRefundId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["amount"] = refund.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["currency"] = refund.Currency
                }
            },
            ct);
        await outboxWriter.EnqueueRefundCompletedAsync(payment, refund, correlationId, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        telemetry?.RecordRefundCompleted(stopwatch.Elapsed.TotalMilliseconds);
        return Map(refund);
    }

    private static OrderRefundDto Map(OrderRefund refund) =>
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
