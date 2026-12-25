using Microsoft.EntityFrameworkCore;
using UserApi.Core.DTOs.Orders;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces;
using UserApi.Core.Interfaces.Inventory;
using UserApi.Core.Interfaces.Orders;
using UserApi.Core.Interfaces.Pricing;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs.Inventory;
using UserApi.Core.Models.Inventory;
using UserApi.Core.Models.Orders;
using UserApi.Core.Models.Payments;
using UserApi.Core.Models.Pricing;
using UserApi.Data;

namespace UserApi.Services.Orders;

public sealed class OrderRegistrationService(
    ApiDbContext db,
    IDeliveryScheduleService deliveryScheduleService,
    IInventoryReservationService inventoryReservations,
    IOrderStateMachine orderStateMachine,
    IPricingEngine pricing)
{
    public async Task<CustomerOrder> CreateAsync(
        CreateCustomerOrderRequestDto request,
        string? userId = null,
        CancellationToken ct = default)
    {
        if (request.Items is null || request.Items.Count == 0)
            throw new BusinessException(OrderErrors.NoItems);

        if (request.PricingQuoteId is not > 0)
            throw new BusinessException(OrderErrors.PricingQuoteRequired);

        var productIds = request.Items.Select(x => x.ProductId).Distinct().ToList();

        var products = await db.Products
            .Where(x => productIds.Contains(x.ProductId))
            .ToListAsync(ct);

        if (products.Count != productIds.Count)
            throw new BusinessException(OrderErrors.ProductNotFound);

        string? shoppingBasketTitle = null;
        int? shoppingBasketId = null;

        if (request.ShoppingBasketId is > 0)
        {
            shoppingBasketId = request.ShoppingBasketId;
            var basket = await db.ShoppingBaskets
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.ShoppingBasketId == request.ShoppingBasketId, ct);

            if (basket is not null)
            {
                shoppingBasketTitle = basket.Title;
            }
        }
        else
        {
            shoppingBasketTitle = "سبد دلخواه";
        }

        var pricingRequest = new PricingRequest(
            userId,
            shoppingBasketId,
            request.Items.Select(x => new PricingRequestItem(x.ProductId, x.Count)).ToList(),
            request.Latitude,
            request.Longitude);

        var quote = await pricing.ValidateQuoteForCheckoutAsync(request.PricingQuoteId.Value, pricingRequest, ct);

        await using var createTransaction = await db.Database.BeginTransactionAsync(ct);

        quote = await db.PricingQuotes
            .Include(x => x.Lines)
            .Include(x => x.Adjustments)
            .FirstAsync(x => x.PricingQuoteId == quote.PricingQuoteId, ct);

        if (quote.Status != PricingQuoteStatuses.Active || quote.UsedAtUtc is not null)
            throw new BusinessException(OrderErrors.IdempotencyConflict, "Pricing quote has already been consumed.");

        if (quote.IsApproximate)
            throw new BusinessException(OrderErrors.PricingQuoteApproximate);

        if (quote.ValidUntilUtc <= DateTime.UtcNow)
            throw new BusinessException(OrderErrors.PricingQuoteExpired);

        var order = new CustomerOrder
        {
            UserId = userId,
            ShoppingBasketId = shoppingBasketId,
            ShoppingBasketTitle = shoppingBasketTitle,
            ReceiverName = request.ReceiverName,
            ReceiverLastName = request.ReceiverLastName,
            ReceiverCellNumber = request.ReceiverCellNumber,
            ReceiverAddress = request.ReceiverAddress,
            ReceiverPlate = request.ReceiverPlate,
            ReceiverFloor = request.ReceiverFloor,
            ReceiverUnit = request.ReceiverUnit,
            ReceiverZipCode = request.ReceiverZipCode,
            GeoNameId = request.GeoNameId,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            WarehouseId = request.WarehouseId,
            HasPod = request.HasPod,
            CreatedAt = DateTime.UtcNow,
            CurrentStateChangedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(30),
            PricingQuoteId = quote.PricingQuoteId,
            PricingRuleSetId = quote.PricingRuleSetId,
            PricingRuleVersion = quote.RuleSetVersion,
            Currency = quote.Currency,
            ItemsGrossAmount = quote.ItemsGrossAmount,
            ItemDiscountAmount = quote.ItemDiscountAmount,
            OrderDiscountAmount = quote.OrderDiscountAmount,
            SubtotalAmount = quote.SubtotalAmount,
            DeliveryFee = quote.DeliveryFee,
            DeliveryDiscountAmount = quote.DeliveryDiscountAmount,
            ServiceFee = quote.ServiceFee,
            TaxAmount = quote.TaxAmount,
            RoundingAdjustment = quote.RoundingAdjustment,
            GrandTotal = quote.GrandTotal,
            TotalAmount = quote.GrandTotal,
            TotalValue = quote.GrandTotal,
            ServiceAreaId = quote.ServiceAreaId,
            ServiceAreaName = quote.ServiceAreaName,
            ServiceAreaGeometryVersion = quote.ServiceAreaGeometryVersion,
            ServiceAreaMinimumOrderAmount = quote.ServiceAreaMinimumOrderAmount,
            ServiceAreaEvaluatedAt = DateTime.UtcNow,
            ServiceAreaEvaluatedLatitude = request.Latitude,
            ServiceAreaEvaluatedLongitude = request.Longitude,
            AppliedCouponCode = quote.AppliedCouponCode,
            PricingCalculatedAtUtc = quote.CreatedAtUtc,
            PricingValidUntilUtc = quote.ValidUntilUtc,
            PricingConfigurationHash = quote.ConfigurationHash,
            PricingResultHash = quote.ResultHash,
            PricingBreakdownJson = System.Text.Json.JsonSerializer.Serialize(new
            {
                quote.ItemsGrossAmount,
                quote.ItemDiscountAmount,
                quote.OrderDiscountAmount,
                quote.SubtotalAmount,
                quote.DeliveryFee,
                quote.DeliveryDiscountAmount,
                quote.ServiceFee,
                quote.TaxAmount,
                quote.RoundingAdjustment,
                quote.GrandTotal,
                Lines = quote.Lines.Select(x => new
                {
                    x.ProductId,
                    x.Quantity,
                    x.BaseUnitPrice,
                    x.EffectiveUnitPrice,
                    x.GrossAmount,
                    x.DiscountAmount,
                    x.TaxAmount,
                    x.NetAmount,
                    x.PriceListId,
                    x.PriceListVersion
                }),
                Adjustments = quote.Adjustments.Select(x => new { x.Type, x.Scope, x.Code, x.Amount, x.Description })
            }),
            Items = new List<CustomerOrderItem>()
        };

        foreach (var line in quote.Lines.OrderBy(x => x.PricingQuoteLineId))
        {
            var product = products.First(x => x.ProductId == line.ProductId);
            var totalPrice = line.NetAmount;

            var orderItem = new CustomerOrderItem
            {
                ProductId = product.ProductId,
                ProductCode = product.SKU,
                ProductName = product.NameFa,
                Count = line.Quantity,
                OrderItemValue = line.EffectiveUnitPrice,
                CodValue = totalPrice,
                UnitPrice = line.EffectiveUnitPrice,
                TotalPrice = totalPrice,
                ProductNameSnapshot = product.NameFa,
                ProductSkuSnapshot = product.SKU,
                BaseUnitPrice = line.BaseUnitPrice,
                EffectiveUnitPrice = line.EffectiveUnitPrice,
                GrossAmount = line.GrossAmount,
                DiscountAmount = line.DiscountAmount,
                TaxAmount = line.TaxAmount,
                NetAmount = line.NetAmount,
                PriceListId = line.PriceListId,
                PriceListVersion = line.PriceListVersion,
                Unit = line.Unit,
                PriceSource = line.UnitPriceSource,
                PricingDetailsJson = line.CalculationDetailsJson
            };

            order.Items.Add(orderItem);
        }

        db.CustomerOrders.Add(order);
        quote.Status = PricingQuoteStatuses.Used;
        quote.UsedAtUtc = DateTime.UtcNow;
        quote.StateVersion += 1;
        await db.SaveChangesAsync(ct);
        quote.CustomerOrderId = order.CustomerOrderId;
        await db.SaveChangesAsync(ct);

        if (request.DeliverySchedule is not null)
        {
            await deliveryScheduleService.AttachScheduleToOrderAsync(
                order.CustomerOrderId,
                request.DeliverySchedule,
                ct);
        }

        await inventoryReservations.CreateAsync(
            new CreateInventoryReservationRequestDto
            {
                BasketId = order.ShoppingBasketId,
                OrderId = order.CustomerOrderId,
                IdempotencyKey = $"order:{order.CustomerOrderId}:hold",
                Items = order.Items.Select(x => new CreateInventoryReservationItemDto
                {
                    ProductId = x.ProductId,
                    Quantity = x.Count
                }).ToList()
            },
            order.UserId,
            order.UserId,
            ct);

        await createTransaction.CommitAsync(ct);

        return order;
    }

    public async Task<CustomerOrder> PayAsync(
        int customerOrderId,
        PayCustomerOrderRequestDto request,
        string? userId = null,
        CancellationToken ct = default)
    {
        var finalUserId = userId;

        if (string.IsNullOrWhiteSpace(finalUserId))
            throw new BusinessException(AuthErrors.UserNotFound);

        var paymentAttemptIdempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? $"order:{customerOrderId}:wallet-payment"
            : request.IdempotencyKey.Trim();

        if (paymentAttemptIdempotencyKey.Length > 160)
            throw new BusinessException(OrderErrors.IdempotencyConflict);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var order = await LoadOrderForUpdateAsync(customerOrderId, ct)
            ?? throw new BusinessException(OrderErrors.NotFound);

        if (order.UserId != finalUserId)
            throw new BusinessException(AuthErrors.UserNotFound);

        await db.Entry(order).Collection(x => x.Items).LoadAsync(ct);

        if (string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
        {
            await StartProcessingAsync(order, request.CorrelationId, ct, allowMissingReservation: true);
            await transaction.CommitAsync(ct);
            return order;
        }

        if (order.Items.Count == 0)
            throw new BusinessException(OrderErrors.NoItems);

        if (order.PricingQuoteId is not > 0 || string.IsNullOrWhiteSpace(order.PricingResultHash))
            throw new BusinessException(OrderErrors.PricingSnapshotMissing);

        if (order.GrandTotal <= 0 || order.TotalAmount != order.GrandTotal)
            throw new BusinessException(OrderErrors.PricingSnapshotInvalid);

        var currency = string.IsNullOrWhiteSpace(order.Currency) ? "IRR" : order.Currency;
        var amount = order.GrandTotal;

        if (amount <= 0)
            throw new BusinessException(OrderErrors.InvalidAmount);

        if (request.ExpectedAmount is not null && request.ExpectedAmount.Value != amount)
            throw new BusinessException(OrderErrors.PaymentAmountMismatch);

        if (!string.IsNullOrWhiteSpace(request.ExpectedCurrency) &&
            !string.Equals(request.ExpectedCurrency, currency, StringComparison.OrdinalIgnoreCase))
            throw new BusinessException(OrderErrors.PaymentCurrencyMismatch);

        var wallet = await db.Wallets
            .FromSqlInterpolated($"""
                SELECT *
                FROM "Wallets"
                WHERE "UserId" = {finalUserId}
                FOR UPDATE
                """)
            .SingleOrDefaultAsync(ct);
        if (wallet is null)
            throw new BusinessException(WalletErrors.NotFound);

        var replayedAttempt = await db.PaymentAttempts
            .AsNoTracking()
            .Where(candidate => candidate.IdempotencyKey == paymentAttemptIdempotencyKey)
            .Select(candidate => new
            {
                candidate.PaymentIntent.OrderId,
                candidate.Status,
                candidate.FailureCode
            })
            .SingleOrDefaultAsync(ct);
        if (replayedAttempt is not null)
        {
            if (replayedAttempt.OrderId != order.CustomerOrderId)
                throw new BusinessException(OrderErrors.IdempotencyConflict);

            if (replayedAttempt.Status == PaymentAttemptStatus.Failed)
            {
                throw new BusinessException(WalletErrors.InsufficientBalance);
            }

            await transaction.CommitAsync(ct);
            return order;
        }

        var now = DateTime.UtcNow;
        var intent = await db.PaymentIntents
            .SingleOrDefaultAsync(candidate => candidate.OrderId == order.CustomerOrderId, ct);
        if (intent is null)
        {
            intent = new PaymentIntent
            {
                OrderId = order.CustomerOrderId,
                UserId = finalUserId,
                Method = "Wallet",
                Amount = amount,
                Currency = currency,
                Status = PaymentIntentStatus.Processing,
                IdempotencyKey = $"order:{order.CustomerOrderId}:payment-intent",
                CorrelationId = request.CorrelationId,
                CreatedAtUtc = now
            };
            db.PaymentIntents.Add(intent);
        }
        else
        {
            if (intent.UserId != finalUserId ||
                intent.Amount != amount ||
                !string.Equals(intent.Currency, currency, StringComparison.OrdinalIgnoreCase))
            {
                throw new BusinessException(OrderErrors.IdempotencyConflict);
            }

            intent.Status = PaymentIntentStatus.Processing;
            intent.FailedAtUtc = null;
            intent.FailureCode = null;
        }

        var attemptNumber = await db.PaymentAttempts
            .CountAsync(candidate => candidate.PaymentIntentId == intent.PaymentIntentId, ct) + 1;
        var attempt = new PaymentAttempt
        {
            PaymentIntentId = intent.PaymentIntentId,
            AttemptNumber = attemptNumber,
            Provider = "InternalWallet",
            ProviderAttemptReference = Guid.NewGuid().ToString("N"),
            Status = PaymentAttemptStatus.Processing,
            Amount = amount,
            Currency = currency,
            IdempotencyKey = paymentAttemptIdempotencyKey,
            CorrelationId = request.CorrelationId,
            CreatedAtUtc = now
        };
        db.PaymentAttempts.Add(attempt);

        if (wallet.Balance < amount)
        {
            intent.Status = PaymentIntentStatus.Failed;
            intent.FailedAtUtc = now;
            intent.FailureCode = WalletErrors.InsufficientBalance.Code;
            attempt.Status = PaymentAttemptStatus.Failed;
            attempt.FailedAtUtc = now;
            attempt.FailureCode = WalletErrors.InsufficientBalance.Code;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            throw new BusinessException(WalletErrors.InsufficientBalance);
        }

        var balanceAfter = wallet.Balance - amount;
        var paymentId = Guid.NewGuid();
        var transactionId = paymentId.ToString("N");
        var payment = new PaymentTransaction
        {
            PaymentTransactionId = paymentId,
            PaymentIntentId = intent.PaymentIntentId,
            PaymentAttemptId = attempt.PaymentAttemptId,
            OrderId = order.CustomerOrderId,
            UserId = finalUserId,
            WalletId = wallet.Id,
            Method = "Wallet",
            Status = PaymentTransactionStatus.Verified,
            Amount = amount,
            EffectiveRefundAmount = 0,
            RefundedAmount = 0,
            Currency = currency,
            IdempotencyKey = paymentAttemptIdempotencyKey,
            ProviderReference = attempt.ProviderAttemptReference,
            CorrelationId = request.CorrelationId ?? transactionId,
            CreatedAtUtc = now,
            VerifiedAtUtc = now
        };
        db.PaymentTransactions.Add(payment);

        intent.Status = PaymentIntentStatus.Succeeded;
        intent.CompletedAtUtc = now;
        attempt.Status = PaymentAttemptStatus.Verified;
        attempt.VerifiedAtUtc = now;

        db.WalletLedgerEntries.Add(new WalletLedgerEntry
        {
            WalletId = wallet.Id,
            UserId = finalUserId,
            PaymentTransactionId = paymentId,
            Direction = WalletLedgerDirection.Debit,
            Amount = amount,
            BalanceAfter = balanceAfter,
            Currency = currency,
            EntryType = "OrderPayment",
            ReferenceType = nameof(CustomerOrder),
            ReferenceId = order.CustomerOrderId.ToString(),
            IdempotencyKey = $"payment:{paymentAttemptIdempotencyKey}",
            CorrelationId = request.CorrelationId ?? transactionId,
            CreatedAtUtc = now
        });

        await orderStateMachine.TransitionAsync(
            order.CustomerOrderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.PaymentVerified,
                ActorType = OrderActorType.InternalSystem,
                ActorUserId = finalUserId,
                ExternalReference = transactionId,
                IdempotencyKey = $"order:{order.CustomerOrderId}:payment:{transactionId}",
                CorrelationId = transactionId,
                Metadata =
                {
                    ["amount"] = amount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["currency"] = currency
                }
            },
            ct);

        await StartProcessingAsync(order, request.CorrelationId ?? transactionId, ct);
        await transaction.CommitAsync(ct);
        return order;
    }

    internal async Task ProcessPendingPaidOrderAsync(
        int orderId,
        string? correlationId,
        CancellationToken ct)
    {
        var order = await LoadOrderForUpdateAsync(orderId, ct)
            ?? throw new BusinessException(OrderErrors.NotFound);

        await StartProcessingAsync(order, correlationId, ct);
    }

    private async Task StartProcessingAsync(
        CustomerOrder order,
        string? correlationId,
        CancellationToken ct,
        bool allowMissingReservation = false)
    {
        if (order.Status != CustomerOrderStatus.Submitted || !string.IsNullOrWhiteSpace(order.FulfillmentTrackingCode))
            return;

        if (allowMissingReservation &&
            (await inventoryReservations.GetByOrderAsync(
                order.CustomerOrderId, order.UserId, requireOwnership: false, ct))?.Status != InventoryReservationStatus.Captured)
        {
            return;
        }

        await orderStateMachine.TransitionAsync(
            order.CustomerOrderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.InternalOrderRegistered,
                ActorType = OrderActorType.InternalSystem,
                IdempotencyKey = $"order:{order.CustomerOrderId}:internal-registration",
                CorrelationId = correlationId
            },
            ct);
    }

    private Task<CustomerOrder?> LoadOrderForUpdateAsync(int orderId, CancellationToken ct) =>
        db.CustomerOrders
            .FromSqlInterpolated($"""
                SELECT *
                FROM "CustomerOrders"
                WHERE "CustomerOrderId" = {orderId}
                FOR UPDATE
                """)
            .SingleOrDefaultAsync(ct);
}
