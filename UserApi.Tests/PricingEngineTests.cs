using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Controllers;
using UserApi.Core.DTOs.Orders;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces;
using UserApi.Core.Interfaces.Orders;
using UserApi.Core.Interfaces.ServiceAreas;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs.Delivery;
using UserApi.Core.Models.DTOs.ServiceAreas;
using UserApi.Core.Models.Inventory;
using UserApi.Core.Models.Orders;
using UserApi.Core.Models.Outbox;
using UserApi.Core.Models.Payments;
using UserApi.Core.Models.Pricing;
using UserApi.Data;
using UserApi.Services;
using UserApi.Services.Inventory;
using UserApi.Services.Orders;
using UserApi.Services.Outbox;
using UserApi.Services.Pricing;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class PricingEngineTests
{
    private readonly PostgresFixture _fixture;

    public PricingEngineTests(PostgresFixture fixture) => _fixture = fixture;

    private static int _ruleVersion = 2_000_000;

    [Fact]
    public async Task CalculateAsync_UsesDeterministicPriceListPriorityAndMaintainsInvariant()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearPricingDataAsync(db);
        var productId = await SeedProductWithPricesAsync(db, regularPrice: 1000, priorityPrice: 800);
        var engine = CreateEngine(db, deliveryFee: 250m);

        var result = await engine.CalculateAsync(new PricingRequest(
            "user-1",
            null,
            [new PricingRequestItem(productId, 2m)],
            35.7m,
            51.4m));

        Assert.Equal(800m, result.Lines.Single().BaseUnitPrice);
        Assert.Equal(1600m, result.ItemsGrossAmount);
        Assert.Equal(250m, result.DeliveryFee);
        Assert.Equal(
            result.ItemsGrossAmount - result.ItemDiscountAmount - result.OrderDiscountAmount + result.DeliveryFee + result.ServiceFee + result.TaxAmount + result.RoundingAdjustment,
            result.GrandTotal);
        Assert.Equal(1850m, result.GrandTotal);
        Assert.Equal("IRR", result.Currency);
        Assert.NotEmpty(result.RequestFingerprint);
        Assert.NotEmpty(result.ResultHash);
    }

    [Fact]
    public async Task CreateAndValidateQuote_RejectsChangedBasketFingerprint()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearPricingDataAsync(db);
        var productId = await SeedProductWithPricesAsync(db, regularPrice: 1200, priorityPrice: null);
        var engine = CreateEngine(db, deliveryFee: 0m);

        var quote = await engine.CreateQuoteAsync(new PricingRequest(
            "customer-1",
            10,
            [new PricingRequestItem(productId, 1m)],
            35.7m,
            51.4m));

        var same = await engine.ValidateQuoteForCheckoutAsync(
            quote.PricingQuoteId,
            new PricingRequest("customer-1", 10, [new PricingRequestItem(productId, 1m)], 35.7m, 51.4m));

        Assert.Equal(quote.PricingQuoteId, same.PricingQuoteId);

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            engine.ValidateQuoteForCheckoutAsync(
                quote.PricingQuoteId,
                new PricingRequest("customer-1", 10, [new PricingRequestItem(productId, 2m)], 35.7m, 51.4m)));

        Assert.Equal("PRICING_QUOTE_BASKET_CHANGED", ex.Code);
    }

    [Fact]
    public async Task CreateQuote_PersistsAuditableBreakdown()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearPricingDataAsync(db);
        var productId = await SeedProductWithPricesAsync(db, regularPrice: 333, priorityPrice: null);
        var engine = CreateEngine(db, deliveryFee: 10m);

        var quote = await engine.CreateQuoteAsync(new PricingRequest(
            "customer-2",
            20,
            [new PricingRequestItem(productId, 3m)],
            35.7m,
            51.4m,
            " Summer10 "));

        var stored = await db.PricingQuotes
            .Include(x => x.Lines)
            .Include(x => x.Adjustments)
            .SingleAsync(x => x.PricingQuoteId == quote.PricingQuoteId);

        Assert.Equal("SUMMER10", stored.AppliedCouponCode);
        Assert.Equal(1009m, stored.GrandTotal);
        Assert.Single(stored.Lines);
        Assert.Single(stored.Adjustments);
        Assert.Equal("Coupon", stored.Adjustments.Single().Type);
        Assert.Equal(stored.GrandTotal, stored.SubtotalAmount + stored.DeliveryFee + stored.ServiceFee + stored.TaxAmount + stored.RoundingAdjustment);
    }

    [Fact]
    public async Task QuoteValidity_ExpiresAtExactValidUntilBoundary()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearPricingDataAsync(db);
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 7, 16, 8, 0, 0, TimeSpan.Zero));
        var productId = await SeedProductWithPricesAsync(db, regularPrice: 500, priorityPrice: null, effectiveAtUtc: clock.GetUtcNow().UtcDateTime);
        var engine = CreateEngine(db, deliveryFee: 0m, clock);

        var quote = await engine.CreateQuoteAsync(new PricingRequest(
            "customer-boundary",
            1,
            [new PricingRequestItem(productId, 1m)],
            35.7m,
            51.4m));

        clock.SetUtcNow(quote.ValidUntilUtc.AddTicks(-1));
        Assert.False(engine.IsExpired(quote));

        clock.SetUtcNow(quote.ValidUntilUtc);
        Assert.True(engine.IsExpired(quote));

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            engine.ValidateQuoteForCheckoutAsync(
                quote.PricingQuoteId,
                new PricingRequest("customer-boundary", 1, [new PricingRequestItem(productId, 1m)], 35.7m, 51.4m)));

        Assert.Equal("PRICING_QUOTE_EXPIRED", ex.Code);
    }

    [Fact]
    public async Task QuoteOrderPayment_UsesOneGrandTotalFromPreviewThroughWalletDebit()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearPricingDataAsync(db);
        await ClearOrderDataAsync(db);
        var productId = await SeedProductWithPricesAsync(db, regularPrice: 1000, priorityPrice: null);
        await EnsureUserAsync(db, "customer-flow");
        db.Wallets.Add(new Wallet { UserId = "customer-flow", Balance = 10_000m });
        await db.SaveChangesAsync();

        var engine = CreateEngine(db, deliveryFee: 200m);
        var quote = await engine.CreateQuoteAsync(new PricingRequest(
            "customer-flow",
            501,
            [new PricingRequestItem(productId, 2m)],
            35.7m,
            51.4m));
        Assert.False(quote.IsApproximate);

        var inventory = CreateInventoryService(db);
        var stateMachine = CreateOrderStateMachine(db, inventory);
        var service = new OrderRegistrationService(db, new FakeDeliveryScheduleService(), inventory, stateMachine, engine);
        var controller = new CustomerOrdersController(service, stateMachine, db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "customer-flow")]))
                }
            }
        };

        var createResult = await controller.Create(
            CreateOrderRequest(quote.PricingQuoteId, productId, "customer-flow"), TestContext.Current.CancellationToken);
        var order = Assert.IsType<OrderResponseDto>(Assert.IsType<OkObjectResult>(createResult).Value);
        Assert.Equal(CustomerOrderStatus.Submitted, order.Status);
        Assert.Equal(InventoryReservationStatus.Active, order.InventoryReservationStatus);
        Assert.Equal(quote.GrandTotal, order.GrandTotal);
        Assert.Equal(quote.GrandTotal, order.TotalAmount);
        Assert.Equal(quote.PricingQuoteId, order.PricingQuoteId);

        var consumed = await db.PricingQuotes.AsNoTracking().SingleAsync(x => x.PricingQuoteId == quote.PricingQuoteId);
        Assert.Equal(PricingQuoteStatuses.Consumed, consumed.Status);
        Assert.Equal(order.CustomerOrderId, consumed.CustomerOrderId);

        var productPrice = await db.ProductPrices.FirstAsync(x => x.ProductId == productId);
        productPrice.PriceIRR = 999_999;
        await db.SaveChangesAsync();
        var historical = await db.CustomerOrders.AsNoTracking().SingleAsync(x => x.CustomerOrderId == order.CustomerOrderId);
        Assert.Equal(quote.GrandTotal, historical.GrandTotal);

        var mismatch = await Assert.ThrowsAsync<BusinessException>(() =>
            service.PayAsync(
                order.CustomerOrderId,
                new PayCustomerOrderRequestDto { ExpectedAmount = quote.GrandTotal + 1, ExpectedCurrency = "IRR" },
                "customer-flow"));
        Assert.Equal("PAYMENT_AMOUNT_MISMATCH", mismatch.Code);

        var walletAfterMismatch = await db.Wallets.AsNoTracking().SingleAsync(x => x.UserId == "customer-flow");
        Assert.Equal(10_000m, walletAfterMismatch.Balance);

        var payResult = await controller.Pay(
            order.CustomerOrderId,
            new PayCustomerOrderRequestDto { ExpectedAmount = quote.GrandTotal, ExpectedCurrency = "IRR" },
            idempotencyKey: null,
            TestContext.Current.CancellationToken);
        var registered = Assert.IsType<OrderResponseDto>(Assert.IsType<OkObjectResult>(payResult).Value);
        Assert.Equal(CustomerOrderStatus.Processing, registered.Status);
        Assert.Equal(InventoryReservationStatus.Captured, registered.InventoryReservationStatus);
        Assert.Null(registered.FulfillmentTrackingCode);

        var refreshResult = await controller.RefreshState(order.CustomerOrderId, TestContext.Current.CancellationToken);
        Assert.Equal(CustomerOrderStatus.Processing,
            Assert.IsType<OrderResponseDto>(Assert.IsType<OkObjectResult>(refreshResult).Value).Status);
        Assert.False(await db.Products.Where(p => p.ProductId == productId).Select(p => p.IsSyncedWithFulfillment).SingleAsync());
        Assert.False(await db.OutboxMessages.AnyAsync());
        Assert.Equal(998m, await db.InventoryLots.Where(lot => lot.ProductId == productId).Select(lot => lot.QtyOnHand).SingleAsync());

        var history = await db.OrderStatusHistories.OrderBy(x => x.StateVersion)
            .Where(x => x.OrderId == order.CustomerOrderId).Select(x => x.Trigger).ToListAsync();
        Assert.Equal([OrderTransitionTrigger.PaymentVerified, OrderTransitionTrigger.InternalOrderRegistered], history);

        var paid = await db.CustomerOrders.AsNoTracking().SingleAsync(x => x.CustomerOrderId == order.CustomerOrderId);
        var wallet = await db.Wallets.AsNoTracking().SingleAsync(x => x.UserId == "customer-flow");
        var payment = await db.PaymentTransactions
            .AsNoTracking()
            .SingleAsync(x => x.OrderId == order.CustomerOrderId);
        var intent = await db.PaymentIntents
            .AsNoTracking()
            .SingleAsync(x => x.PaymentIntentId == payment.PaymentIntentId);
        var attempt = await db.PaymentAttempts
            .AsNoTracking()
            .SingleAsync(x => x.PaymentAttemptId == payment.PaymentAttemptId);
        var ledger = await db.WalletLedgerEntries
            .AsNoTracking()
            .SingleAsync(x => x.PaymentTransactionId == payment.PaymentTransactionId);
        Assert.Equal("Paid", paid.PaymentStatus);
        Assert.Equal(10_000m - quote.GrandTotal, wallet.Balance);
        Assert.Equal(Core.Models.Payments.PaymentTransactionStatus.Verified, payment.Status);
        Assert.Equal(Core.Models.Payments.PaymentIntentStatus.Succeeded, intent.Status);
        Assert.Equal(Core.Models.Payments.PaymentAttemptStatus.Verified, attempt.Status);
        Assert.Equal(quote.GrandTotal, ledger.Amount);
        Assert.Equal(Core.Models.Payments.WalletLedgerDirection.Debit, ledger.Direction);
        Assert.Equal(wallet.Balance, ledger.BalanceAfter);
    }

    [Fact]
    public async Task PayAsync_AlreadyPaidLegacyOrderWithoutReservation_ReturnsExistingOrder()
    {
        await using var db = _fixture.CreateDbContext();
        const string userId = "customer-legacy-paid-no-reservation";
        await EnsureUserAsync(db, userId);
        var order = new CustomerOrder
        {
            UserId = userId,
            ReceiverName = "Test",
            ReceiverLastName = "Customer",
            ReceiverCellNumber = "09120000000",
            ReceiverAddress = "Test Address",
            ReceiverZipCode = "1234567890",
            GeoNameId = "geo",
            PaymentStatus = "Paid",
            PaidAt = DateTime.UtcNow
        };
        db.CustomerOrders.Add(order);
        await db.SaveChangesAsync();

        var service = CreateOrderService(db, CreateEngine(db, deliveryFee: 0m));
        var replay = await service.PayAsync(order.CustomerOrderId, new PayCustomerOrderRequestDto(), userId);

        Assert.Equal(CustomerOrderStatus.Submitted, replay.Status);
        Assert.Equal("Paid", replay.PaymentStatus);
        Assert.False(await db.OrderStatusHistories.AnyAsync(x => x.OrderId == order.CustomerOrderId));
    }

    [Fact]
    public async Task LegacyPendingRegistration_DispatchesInternally()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearPricingDataAsync(db);
        await ClearOrderDataAsync(db);
        const string userId = "customer-legacy-registration";
        await EnsureUserAsync(db, userId);
        var productId = await SeedProductWithPricesAsync(db, regularPrice: 1000, priorityPrice: null);
        var engine = CreateEngine(db, deliveryFee: 0m);
        var quote = await engine.CreateQuoteAsync(new PricingRequest(
            userId, 501, [new PricingRequestItem(productId, 2m)], 35.7m, 51.4m));
        var inventory = CreateInventoryService(db);
        var stateMachine = CreateOrderStateMachine(db, inventory);
        var orders = new OrderRegistrationService(db, new FakeDeliveryScheduleService(), inventory, stateMachine, engine);
        var order = await orders.CreateAsync(CreateOrderRequest(quote.PricingQuoteId, productId, userId), userId);
        const string paymentReference = "legacy-wallet-payment";
        await stateMachine.TransitionAsync(order.CustomerOrderId, new OrderTransitionContext
        {
            Trigger = OrderTransitionTrigger.PaymentVerified,
            ActorType = OrderActorType.InternalSystem,
            ExternalReference = paymentReference,
            Metadata = { ["amount"] = order.GrandTotal.ToString(System.Globalization.CultureInfo.InvariantCulture) }
        });

        var now = DateTime.UtcNow;
        var eventId = Guid.NewGuid();
        var aggregateId = order.CustomerOrderId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var payload = new FulfillmentRegistrationRequestedPayload(order.CustomerOrderId, userId, order.GrandTotal, "IRR", paymentReference);
        var envelope = new IntegrationEventEnvelope<FulfillmentRegistrationRequestedPayload>(
            eventId, OutboxEventTypes.FulfillmentRegistrationRequested, 1, now, "icscore.user-api",
            nameof(CustomerOrder), aggregateId, order.StateVersion, "legacy-registration", null, "legacy-registration", null, payload);
        var message = new OutboxMessage
        {
            EventId = eventId,
            EventType = envelope.EventType,
            Producer = envelope.Producer,
            AggregateType = envelope.AggregateType,
            AggregateId = aggregateId,
            Destination = "fulfillment.http",
            PayloadJson = JsonSerializer.Serialize(envelope, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
            Status = OutboxMessageStatus.Pending,
            CreatedAtUtc = now,
            OccurredAtUtc = now,
            AvailableAtUtc = now,
            CorrelationId = envelope.CorrelationId
        };
        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync();

        var handler = new LegacyFulfillmentRegistrationHandler(orders);
        var dispatcher = new OutboxDispatcher(db, [handler], Options.Create(new OutboxOptions()),
            NullLogger<OutboxDispatcher>.Instance);
        Assert.Equal(1, await dispatcher.DispatchBatchAsync());

        var saved = await db.CustomerOrders.AsNoTracking().SingleAsync(x => x.CustomerOrderId == order.CustomerOrderId);
        Assert.Equal(CustomerOrderStatus.Processing, saved.Status);
        Assert.Null(saved.FulfillmentTrackingCode);
        Assert.Equal(OutboxMessageStatus.Published, await db.OutboxMessages
            .Where(x => x.Id == message.Id).Select(x => x.Status).SingleAsync());
        Assert.Single(await db.OrderStatusHistories.Where(x => x.OrderId == saved.CustomerOrderId &&
            x.Trigger == OrderTransitionTrigger.InternalOrderRegistered && x.CorrelationId == message.CorrelationId).ToListAsync());
    }

    [Fact]
    public async Task QuoteOrderPayment_ConcurrentPaymentAttempts_DebitWalletOnlyOnce()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearPricingDataAsync(db);
        await ClearOrderDataAsync(db);
        var productId = await SeedProductWithPricesAsync(db, regularPrice: 1000, priorityPrice: null);
        await EnsureUserAsync(db, "customer-concurrent-pay");

        var engine = CreateEngine(db, deliveryFee: 0m);
        var quote = await engine.CreateQuoteAsync(new PricingRequest(
            "customer-concurrent-pay",
            601,
            [new PricingRequestItem(productId, 2m)],
            35.7m,
            51.4m));

        db.Wallets.Add(new Wallet { UserId = "customer-concurrent-pay", Balance = quote.GrandTotal });
        await db.SaveChangesAsync();

        var order = await CreateOrderService(db, engine).CreateAsync(
            CreateOrderRequest(quote.PricingQuoteId, productId, "customer-concurrent-pay", basketId: 601),
            "customer-concurrent-pay");

        async Task<string> PayAsync()
        {
            await using var payDb = _fixture.CreateDbContext();
            var payService = CreateOrderService(payDb, CreateEngine(payDb, deliveryFee: 0m));

            try
            {
                await payService.PayAsync(
                    order.CustomerOrderId,
                    new PayCustomerOrderRequestDto { ExpectedAmount = quote.GrandTotal, ExpectedCurrency = "IRR" },
                    "customer-concurrent-pay");
                return "paid";
            }
            catch (BusinessException ex) when (ex.Code == "INSUFFICIENT_BALANCE")
            {
                return ex.Code;
            }
        }

        var results = await Task.WhenAll(PayAsync(), PayAsync());

        Assert.All(results, result => Assert.Equal("paid", result));

        await using var verifyDb = _fixture.CreateDbContext();
        var wallet = await verifyDb.Wallets.AsNoTracking().SingleAsync(x => x.UserId == "customer-concurrent-pay");
        var paid = await verifyDb.CustomerOrders.AsNoTracking().SingleAsync(x => x.CustomerOrderId == order.CustomerOrderId);
        var fulfillmentRequests = await verifyDb.OutboxMessages.CountAsync(
            x => x.EventType == "fulfillment.registration-requested.v1" &&
                 x.AggregateType == nameof(CustomerOrder) &&
                 x.AggregateId == order.CustomerOrderId.ToString());
        var paymentCount = await verifyDb.PaymentTransactions.CountAsync(
            x => x.OrderId == order.CustomerOrderId);
        var intentCount = await verifyDb.PaymentIntents.CountAsync(
            x => x.OrderId == order.CustomerOrderId);
        var attemptCount = await verifyDb.PaymentAttempts.CountAsync(
            x => x.PaymentIntent.OrderId == order.CustomerOrderId);
        var debitCount = await verifyDb.WalletLedgerEntries.CountAsync(
            x => x.ReferenceType == nameof(CustomerOrder) &&
                 x.ReferenceId == order.CustomerOrderId.ToString());

        Assert.Equal(0m, wallet.Balance);
        Assert.Equal("Paid", paid.PaymentStatus);
        Assert.Equal(CustomerOrderStatus.Processing, paid.Status);
        Assert.Equal(0, fulfillmentRequests);
        Assert.Equal(1, await verifyDb.OrderStatusHistories.CountAsync(
            x => x.OrderId == order.CustomerOrderId && x.Trigger == OrderTransitionTrigger.InternalOrderRegistered));
        Assert.Equal(1, paymentCount);
        Assert.Equal(1, intentCount);
        Assert.Equal(1, attemptCount);
        Assert.Equal(1, debitCount);
    }

    [Fact]
    public async Task Wallet_OneHundredConcurrentDoubleSpendRaces_AllowOnlyOneOrder()
    {
        await using var setupDb = _fixture.CreateDbContext();
        await ClearPricingDataAsync(setupDb);
        await ClearOrderDataAsync(setupDb);
        var productId = await SeedProductWithPricesAsync(
            setupDb,
            regularPrice: 1000,
            priorityPrice: null);

        for (var round = 0; round < 100; round++)
        {
            var runId = Guid.NewGuid().ToString("N");
            var userId = $"double-spend-{runId}";
            await EnsureUserAsync(setupDb, userId);
            var engine = CreateEngine(setupDb, deliveryFee: 0m);
            var firstQuote = await engine.CreateQuoteAsync(new PricingRequest(
                userId,
                10_000 + round * 2,
                [new PricingRequestItem(productId, 1m)],
                35.7m,
                51.4m));
            var secondQuote = await engine.CreateQuoteAsync(new PricingRequest(
                userId,
                10_001 + round * 2,
                [new PricingRequestItem(productId, 1m)],
                35.7m,
                51.4m));

            var wallet = new Wallet { UserId = userId, Balance = firstQuote.GrandTotal };
            setupDb.Wallets.Add(wallet);
            await setupDb.SaveChangesAsync();

            var orders = CreateOrderService(setupDb, engine);
            var firstOrder = await orders.CreateAsync(
                CreateOrderRequest(
                    firstQuote.PricingQuoteId,
                    productId,
                    userId,
                    basketId: 10_000 + round * 2,
                    quantity: 1m),
                userId);
            var secondOrder = await orders.CreateAsync(
                CreateOrderRequest(
                    secondQuote.PricingQuoteId,
                    productId,
                    userId,
                    basketId: 10_001 + round * 2,
                    quantity: 1m),
                userId);

            async Task<bool> TryPayAsync(int orderId, decimal amount)
            {
                await using var payDb = _fixture.CreateDbContext();
                try
                {
                    await CreateOrderService(payDb, CreateEngine(payDb, deliveryFee: 0m))
                        .PayAsync(
                            orderId,
                            new PayCustomerOrderRequestDto
                            {
                                ExpectedAmount = amount,
                                ExpectedCurrency = "IRR"
                            },
                            userId);
                    return true;
                }
                catch (BusinessException ex) when (ex.Code == "INSUFFICIENT_BALANCE")
                {
                    return false;
                }
            }

            var results = await Task.WhenAll(
                TryPayAsync(firstOrder.CustomerOrderId, firstQuote.GrandTotal),
                TryPayAsync(secondOrder.CustomerOrderId, secondQuote.GrandTotal));

            await using var verifyDb = _fixture.CreateDbContext();
            var orderIds = new[] { firstOrder.CustomerOrderId, secondOrder.CustomerOrderId };
            Assert.Equal(1, results.Count(x => x));
            Assert.Equal(
                1,
                await verifyDb.CustomerOrders.CountAsync(
                    x => orderIds.Contains(x.CustomerOrderId) && x.PaymentStatus == "Paid"));
            Assert.Equal(
                firstQuote.GrandTotal,
                await verifyDb.WalletLedgerEntries
                    .Where(x => x.WalletId == wallet.Id && x.Direction == WalletLedgerDirection.Debit)
                    .SumAsync(x => x.Amount));
            Assert.Equal(
                0m,
                await verifyDb.Wallets
                    .Where(x => x.Id == wallet.Id)
                    .Select(x => x.Balance)
                    .SingleAsync());
        }
    }

    [Fact]
    public async Task OrderCreation_RejectsMissingApproximateAndExpiredQuotes()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearPricingDataAsync(db);
        await ClearOrderDataAsync(db);
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 7, 16, 9, 0, 0, TimeSpan.Zero));
        var productId = await SeedProductWithPricesAsync(db, regularPrice: 700, priorityPrice: null, effectiveAtUtc: clock.GetUtcNow().UtcDateTime);
        var engine = CreateEngine(db, deliveryFee: 100m, clock);
        var service = CreateOrderService(db, engine);

        var missing = await Assert.ThrowsAsync<BusinessException>(() =>
            service.CreateAsync(CreateOrderRequest(null, productId, "customer-reject", basketId: 502, quantity: 1m), "customer-reject"));
        Assert.Equal("PRICING_QUOTE_REQUIRED", missing.Code);

        var approximate = await engine.CreateQuoteAsync(new PricingRequest(
            "customer-reject",
            502,
            [new PricingRequestItem(productId, 1m)],
            null,
            null));
        Assert.True(approximate.IsApproximate);
        var approximateEx = await Assert.ThrowsAsync<BusinessException>(() =>
            service.CreateAsync(CreateOrderRequest(approximate.PricingQuoteId, productId, "customer-reject", basketId: 502, quantity: 1m, latitude: null, longitude: null), "customer-reject"));
        Assert.Equal("PRICING_QUOTE_APPROXIMATE", approximateEx.Code);

        clock.SetUtcNow(new DateTime(2026, 7, 16, 9, 0, 1, DateTimeKind.Utc));
        var expiring = await engine.CreateQuoteAsync(new PricingRequest(
            "customer-reject",
            502,
            [new PricingRequestItem(productId, 1m)],
            35.7m,
            51.4m));
        clock.SetUtcNow(expiring.ValidUntilUtc);
        var expired = await Assert.ThrowsAsync<BusinessException>(() =>
            service.CreateAsync(CreateOrderRequest(expiring.PricingQuoteId, productId, "customer-reject", basketId: 502, quantity: 1m), "customer-reject"));
        Assert.Equal("PRICING_QUOTE_EXPIRED", expired.Code);

        Assert.False(await db.CustomerOrders.AnyAsync(x => x.UserId == "customer-reject"));
    }

    private static PricingEngine CreateEngine(ApiDbContext db, decimal deliveryFee, TimeProvider? clock = null) =>
        new(
            db,
            new FakeServiceAreaLookup(deliveryFee),
            Options.Create(new PricingOptions
            {
                QuoteValidityMinutes = 15,
                Currency = "IRR",
                MoneyScale = 0,
                MidpointRounding = MidpointRounding.AwayFromZero
            }),
            clock);

    private static async Task<int> SeedProductWithPricesAsync(
        ApiDbContext db,
        long regularPrice,
        long? priorityPrice,
        DateTime? effectiveAtUtc = null)
    {
        var effectiveAt = DateTime.SpecifyKind(effectiveAtUtc ?? DateTime.UtcNow, DateTimeKind.Utc);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var category = new Category { Name = $"pricing-cat-{suffix}", Name_fa = $"pricing-cat-fa-{suffix}" };
        var unit = new Unit { Name = $"unit-{suffix}", Name_fa = $"unit-fa-{suffix}", Symbol = "pcs" };
        var store = new Store { Name = $"pricing-store-{suffix}", Name_fa = $"pricing-store-fa-{suffix}" };
        db.Categories.Add(category);
        db.Units.Add(unit);
        db.Stores.Add(store);
        await db.SaveChangesAsync();

        var product = new Product
        {
            SKU = $"SKU-{suffix}",
            NameFa = $"Product {suffix}",
            CategoryId = category.CategoryId,
            UnitId = unit.UnitId,
            IsActive = true
        };

        var regular = new PriceList { Name = $"Regular-{suffix}", Currency = "IRR", IsActive = true, Priority = 0, Version = 1 };
        db.Products.Add(product);
        db.PriceLists.Add(regular);
        await db.SaveChangesAsync();

        db.InventoryLots.Add(new InventoryLot
        {
            ProductId = product.ProductId,
            StoreId = store.StoreId,
            QtyOnHand = 1000m,
            ReceivedAt = DateTime.UtcNow
        });

        db.ProductPrices.Add(new ProductPrice
        {
            ProductId = product.ProductId,
            PriceListId = regular.PriceListId,
            PriceIRR = regularPrice,
            ValidFrom = effectiveAt.AddDays(-1)
        });

        if (priorityPrice is not null)
        {
            var priority = new PriceList { Name = $"Priority-{suffix}", Currency = "IRR", IsActive = true, Priority = 10, Version = 2 };
            db.PriceLists.Add(priority);
            await db.SaveChangesAsync();
            db.ProductPrices.Add(new ProductPrice
            {
                ProductId = product.ProductId,
                PriceListId = priority.PriceListId,
                PriceIRR = priorityPrice.Value,
                ValidFrom = effectiveAt.AddDays(-1)
            });
        }

        db.PricingRuleSets.Add(new PricingRuleSet
        {
            Version = Interlocked.Increment(ref _ruleVersion),
            Status = "Published",
            Currency = "IRR",
            EffectiveFromUtc = effectiveAt.AddDays(-1),
            RoundingPolicyCode = "IRR-0DP-AWAY_FROM_ZERO",
            RoundingPolicyVersion = 1,
            TaxPolicyCode = "NO_TAX",
            ServiceFeePolicyCode = "ZERO_SERVICE_FEE",
            DiscountPolicyCode = "NO_OFFERS_OR_COUPONS",
            ConfigurationHash = Guid.NewGuid().ToString("N")
        });

        await db.SaveChangesAsync();
        return product.ProductId;
    }

    private static async Task ClearPricingDataAsync(ApiDbContext db)
    {
        await db.PricingQuoteAdjustments.ExecuteDeleteAsync();
        await db.PricingQuoteLines.ExecuteDeleteAsync();
        await db.PricingQuotes.ExecuteDeleteAsync();
        await db.PricingRuleSets.ExecuteDeleteAsync();
    }

    private static async Task ClearOrderDataAsync(ApiDbContext db)
    {
        await db.Database.ExecuteSqlRawAsync(
            """
            TRUNCATE TABLE
                "WalletLedgerEntries",
                "OrderRefunds",
                "PaymentTransactions",
                "PaymentAttempts",
                "PaymentIntents",
                "InboxMessages",
                "OutboxMessages",
                "InventoryReservationItems",
                "InventoryReservations",
                "OrderStatusHistories",
                "CustomerOrderItems",
                "CustomerOrders",
                "Wallets"
            RESTART IDENTITY CASCADE
            """);
    }

    private static async Task EnsureUserAsync(ApiDbContext db, string userId)
    {
        if (await db.Users.AnyAsync(x => x.Id == userId))
            return;

        db.Users.Add(new ApplicationUser
        {
            Id = userId,
            UserName = $"{userId}@example.test",
            NormalizedUserName = $"{userId}@example.test".ToUpperInvariant(),
            Email = $"{userId}@example.test",
            NormalizedEmail = $"{userId}@example.test".ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString("N")
        });
        await db.SaveChangesAsync();
    }

    private static CreateCustomerOrderRequestDto CreateOrderRequest(
        long? quoteId,
        int productId,
        string userId,
        int basketId = 501,
        decimal quantity = 2m,
        decimal? latitude = 35.7m,
        decimal? longitude = 51.4m) => new()
    {
        ReceiverName = "Test",
        ReceiverLastName = "User",
        ReceiverCellNumber = "09120000000",
        ReceiverAddress = "Address",
        ReceiverZipCode = "1234567890",
        GeoNameId = "geo",
        Latitude = latitude,
        Longitude = longitude,
        ShoppingBasketId = basketId,
        PricingQuoteId = quoteId,
        Items = [new CreateCustomerOrderItemDto { ProductId = productId, Count = quantity, OrderItemValue = 1m }]
    };

    private static OrderRegistrationService CreateOrderService(ApiDbContext db, PricingEngine engine)
    {
        var inventory = CreateInventoryService(db);
        return new OrderRegistrationService(db, new FakeDeliveryScheduleService(), inventory,
            CreateOrderStateMachine(db, inventory), engine);
    }

    private static InventoryReservationService CreateInventoryService(ApiDbContext db) =>
        new(db, Options.Create(new InventoryReservationOptions()), NullLogger<InventoryReservationService>.Instance);

    private static OrderStateMachine CreateOrderStateMachine(ApiDbContext db, InventoryReservationService inventory) =>
        new(db, inventory, NullLogger<OrderStateMachine>.Instance);

    private sealed class FakeServiceAreaLookup(decimal deliveryFee) : IServiceAreaLookupService
    {
        public Task<ServiceAreaLookupResponseDto> LookupAsync(ServiceAreaLookupRequestDto request, CancellationToken ct = default) =>
            Task.FromResult(CreateResponse(request.BasketAmount ?? 0m));

        public Task<ServiceAreaLookupResponseDto> EnsureServiceableAsync(decimal? latitude, decimal? longitude, decimal orderAmount, DateTime? evaluationTime = null, CancellationToken ct = default) =>
            Task.FromResult(CreateResponse(orderAmount));

        private ServiceAreaLookupResponseDto CreateResponse(decimal amount) => new()
        {
            IsServiceable = true,
            ServiceAreaId = 123,
            ServiceAreaName = "Pricing Test Area",
            GeometryVersion = 1,
            DeliveryFee = deliveryFee,
            MinimumOrderAmount = 0,
            MeetsMinimumOrder = amount >= 0,
            IsCurrentlyActive = true,
            EvaluatedAt = DateTime.UtcNow
        };
    }

    private sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;
        public override DateTimeOffset GetUtcNow() => _utcNow;
        public void SetUtcNow(DateTime utcNow) => _utcNow = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc));
    }

    private sealed class FakeDeliveryScheduleService : IDeliveryScheduleService
    {
        public Task<ServiceResponse<DeliveryPlanningPolicyDto>> GetPolicyAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ServiceResponse<IReadOnlyList<DeliveryDateDto>>> GetAvailableDatesAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ServiceResponse<IReadOnlyList<DeliverySlotDto>>> GetAvailableSlotsForDateAsync(string date, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ServiceResponse<DeliveryScheduleDto>> BuildDefaultPreviewAsync(string startDate, string? time, int? intervalDays, int? count, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ServiceResponse<DeliveryScheduleDto>> ValidateScheduleAsync(ValidateDeliveryScheduleRequestDto request, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<UserApi.Core.Domain.Delivery.Entities.OrderDeliverySchedule> AttachScheduleToOrderAsync(int customerOrderId, ValidateDeliveryScheduleRequestDto request, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
