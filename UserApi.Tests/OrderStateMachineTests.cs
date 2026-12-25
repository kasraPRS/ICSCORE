using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text.RegularExpressions;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces.Inventory;
using UserApi.Core.Interfaces.Orders;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs.Inventory;
using UserApi.Core.Models.Inventory;
using UserApi.Core.Models.Orders;
using UserApi.Core.Models.Payments;
using UserApi.Data;
using UserApi.Services.Orders;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class OrderStateMachineTests
{
    private readonly PostgresFixture _fixture;

    public OrderStateMachineTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public void OrderState_Matrix_IsConsistent()
    {
        using var db = _fixture.CreateDbContext();
        var stateMachine = CreateStateMachine(db);
        var definitions = stateMachine.GetDefinitions();
        var knownStatuses = Enum.GetValues<CustomerOrderStatus>().ToHashSet();

        Assert.NotEmpty(definitions);
        Assert.All(definitions, d =>
        {
            Assert.Contains(d.FromStatus, knownStatuses);
            Assert.Contains(d.ToStatus, knownStatuses);
            Assert.NotEmpty(d.AllowedActors);
            if (d.IsSensitive)
                Assert.True(d.RequiresReason);
        });

        Assert.Equal(definitions.Count, definitions.Select(d => (d.FromStatus, d.ToStatus, d.Trigger)).Distinct().Count());

        var terminalStates = new[]
        {
            CustomerOrderStatus.Delivered,
            CustomerOrderStatus.Cancelled,
            CustomerOrderStatus.Expired
        };
        foreach (var terminal in terminalStates)
        {
            Assert.DoesNotContain(
                definitions,
                d => d.FromStatus == terminal &&
                     d.Trigger != OrderTransitionTrigger.AdministrativeOverride &&
                     d.Trigger is not (OrderTransitionTrigger.RefundRequested or
                         OrderTransitionTrigger.RefundCompleted or
                         OrderTransitionTrigger.RefundFailed));
        }
    }

    [Fact]
    public async Task OrderState_Transition_SavesStatusVersionAndHistory()
    {
        await using var db = _fixture.CreateDbContext();
        var order = await SeedOrderAsync(db);
        var stateMachine = CreateStateMachine(db);

        var result = await stateMachine.TransitionAsync(
            order.CustomerOrderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.ManualReviewRequested,
                ActorType = OrderActorType.Admin,
                ActorUserId = "admin-1",
                Reason = "Address requires verification.",
                ExpectedStateVersion = 0,
                IdempotencyKey = $"review-{Guid.NewGuid():N}"
            });

        var saved = await db.CustomerOrders.AsNoTracking().SingleAsync(x => x.CustomerOrderId == order.CustomerOrderId);
        var history = await db.OrderStatusHistories.AsNoTracking().SingleAsync(x => x.OrderId == order.CustomerOrderId);

        Assert.Equal(CustomerOrderStatus.ManualReview, saved.Status);
        Assert.Equal(1, saved.StateVersion);
        Assert.Equal(CustomerOrderStatus.Submitted, result.FromStatus);
        Assert.Equal(CustomerOrderStatus.ManualReview, result.ToStatus);
        Assert.Equal(1, history.StateVersion);
        Assert.Equal("Address requires verification.", history.Reason);
    }

    [Fact]
    public async Task OrderState_DatabaseRejectsDirectStatusUpdateWithoutMatchingHistory()
    {
        await using var db = _fixture.CreateDbContext();
        var order = await SeedOrderAsync(db);

        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync(
            """
            UPDATE "CustomerOrders"
            SET "Status" = 80, "StateVersion" = "StateVersion" + 1
            WHERE "CustomerOrderId" = {0}
            """,
            order.CustomerOrderId));
    }

    [Fact]
    public async Task OrderState_InvalidTransition_DoesNotCreateHistory()
    {
        await using var db = _fixture.CreateDbContext();
        var order = await SeedOrderAsync(db, CustomerOrderStatus.Delivered, "Paid");
        var stateMachine = CreateStateMachine(db);

        await Assert.ThrowsAsync<BusinessException>(() =>
            stateMachine.TransitionAsync(
                order.CustomerOrderId,
                new OrderTransitionContext
                {
                    Trigger = OrderTransitionTrigger.CustomerCancellation,
                    ActorType = OrderActorType.Customer,
                    ActorUserId = order.UserId,
                    Reason = "changed mind"
                }));

        Assert.Equal(0, await db.OrderStatusHistories.CountAsync(x => x.OrderId == order.CustomerOrderId));
    }

    [Fact]
    public async Task OrderState_ReasonAndActorRules_AreEnforced()
    {
        await using var db = _fixture.CreateDbContext();
        var order = await SeedOrderAsync(db);
        var stateMachine = CreateStateMachine(db);

        var missingReason = await Assert.ThrowsAsync<BusinessException>(() =>
            stateMachine.TransitionAsync(
                order.CustomerOrderId,
                new OrderTransitionContext
                {
                    Trigger = OrderTransitionTrigger.ManualReviewRequested,
                    ActorType = OrderActorType.Admin
                }));
        Assert.Equal("ORDER_REASON_REQUIRED", missingReason.Code);

        var wrongActor = await Assert.ThrowsAsync<BusinessException>(() =>
            stateMachine.TransitionAsync(
                order.CustomerOrderId,
                new OrderTransitionContext
                {
                    Trigger = OrderTransitionTrigger.ManualReviewRequested,
                    ActorType = OrderActorType.Customer,
                    Reason = "review"
                }));
        Assert.Equal("ORDER_ACTOR_NOT_ALLOWED", wrongActor.Code);
    }

    [Fact]
    public async Task OrderState_ExpectedVersionConflict_DoesNotCreateHistory()
    {
        await using var db = _fixture.CreateDbContext();
        var order = await SeedOrderAsync(db);
        var stateMachine = CreateStateMachine(db);

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            stateMachine.TransitionAsync(
                order.CustomerOrderId,
                new OrderTransitionContext
                {
                    Trigger = OrderTransitionTrigger.ManualReviewRequested,
                    ActorType = OrderActorType.Admin,
                    Reason = "review",
                    ExpectedStateVersion = 42
                }));

        Assert.Equal("ORDER_STATE_VERSION_CONFLICT", ex.Code);
        Assert.Equal(0, await db.OrderStatusHistories.CountAsync(x => x.OrderId == order.CustomerOrderId));
    }

    [Fact]
    public async Task OrderState_Idempotency_ReplaysWithoutIncrementingVersion()
    {
        await using var db = _fixture.CreateDbContext();
        var order = await SeedOrderAsync(db);
        var stateMachine = CreateStateMachine(db);
        var key = $"idem-{Guid.NewGuid():N}";

        var first = await stateMachine.TransitionAsync(
            order.CustomerOrderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.ManualReviewRequested,
                ActorType = OrderActorType.Admin,
                Reason = "review",
                IdempotencyKey = key
            });

        var second = await stateMachine.TransitionAsync(
            order.CustomerOrderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.ManualReviewRequested,
                ActorType = OrderActorType.Admin,
                Reason = "review",
                IdempotencyKey = key
            });

        var saved = await db.CustomerOrders.AsNoTracking().SingleAsync(x => x.CustomerOrderId == order.CustomerOrderId);
        Assert.False(first.IsIdempotentReplay);
        Assert.True(second.IsIdempotentReplay);
        Assert.Equal(1, saved.StateVersion);
        Assert.Equal(1, await db.OrderStatusHistories.CountAsync(x => x.OrderId == order.CustomerOrderId));
    }

    [Fact]
    public async Task OrderState_IdempotencyKey_ReusedWithDifferentTriggerIsRejected()
    {
        await using var db = _fixture.CreateDbContext();
        var order = await SeedOrderAsync(db);
        var stateMachine = CreateStateMachine(db);
        var key = $"idem-conflict-{Guid.NewGuid():N}";

        await stateMachine.TransitionAsync(
            order.CustomerOrderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.ManualReviewRequested,
                ActorType = OrderActorType.Admin,
                Reason = "review",
                IdempotencyKey = key
            });

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            stateMachine.TransitionAsync(
                order.CustomerOrderId,
                new OrderTransitionContext
                {
                    Trigger = OrderTransitionTrigger.ManualReviewApproved,
                    ActorType = OrderActorType.Admin,
                    Reason = "approve",
                    IdempotencyKey = key
                }));

        Assert.Equal("ORDER_IDEMPOTENCY_CONFLICT", ex.Code);
        Assert.Equal(1, await db.OrderStatusHistories.CountAsync(x => x.OrderId == order.CustomerOrderId));
    }

    [Fact]
    public async Task OrderState_Expiration_OnlyExpiresUnpaidOrders()
    {
        await using var db = _fixture.CreateDbContext();
        var unpaid = await SeedOrderAsync(db, expiresAtUtc: DateTime.UtcNow.AddMinutes(-5));
        var paid = await SeedOrderAsync(db, paymentStatus: "Paid", expiresAtUtc: DateTime.UtcNow.AddMinutes(-5));
        var job = new OrderExpirationJob(db, CreateStateMachine(db), NullLogger<OrderExpirationJob>.Instance);

        var count = await job.ExpirePendingOrdersAsync();

        var unpaidSaved = await db.CustomerOrders.AsNoTracking().SingleAsync(x => x.CustomerOrderId == unpaid.CustomerOrderId);
        var paidSaved = await db.CustomerOrders.AsNoTracking().SingleAsync(x => x.CustomerOrderId == paid.CustomerOrderId);
        Assert.Equal(1, count);
        Assert.Equal(CustomerOrderStatus.Expired, unpaidSaved.Status);
        Assert.Equal(CustomerOrderStatus.Submitted, paidSaved.Status);
    }

    [Fact]
    public async Task OrderState_Refund_RequestRequiresPaidAndCapsAmount()
    {
        await using var db = _fixture.CreateDbContext();
        var order = await SeedOrderAsync(db, CustomerOrderStatus.Cancelled, "Paid", totalAmount: 100m);
        await SeedPaidWalletTransactionAsync(db, order);
        var stateMachine = CreateStateMachine(db);

        var refund = await stateMachine.RequestRefundAsync(
            order.CustomerOrderId,
            new OrderRefundRequest
            {
                Amount = 40m,
                Reason = "Customer refund",
                IdempotencyKey = $"refund-{Guid.NewGuid():N}"
            },
            new OrderTransitionContext
            {
                ActorType = OrderActorType.Admin,
                Reason = "Customer refund"
            });

        Assert.Equal(OrderRefundStatus.Requested, refund.Status);

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            stateMachine.RequestRefundAsync(
                order.CustomerOrderId,
                new OrderRefundRequest
                {
                    Amount = 70m,
                    Reason = "too much",
                    IdempotencyKey = $"refund-{Guid.NewGuid():N}"
                },
                new OrderTransitionContext { ActorType = OrderActorType.Admin, Reason = "too much" }));
        Assert.Equal("ORDER_REFUND_EXCEEDS_PAID_AMOUNT", ex.Code);
    }

    [Fact]
    public async Task OrderState_PaymentCallback_RequiresValidAmountAndReference()
    {
        await using var db = _fixture.CreateDbContext();
        var order = await SeedOrderAsync(db, totalAmount: 250m);
        var stateMachine = CreateStateMachine(db);

        var badAmount = await Assert.ThrowsAsync<BusinessException>(() =>
            stateMachine.TransitionAsync(
                order.CustomerOrderId,
                new OrderTransitionContext
                {
                    Trigger = OrderTransitionTrigger.PaymentCallback,
                    ActorType = OrderActorType.PaymentSystem,
                    ExternalReference = "pay-bad",
                    Metadata = { ["amount"] = "200", ["currency"] = "IRR" }
                }));

        var missingReference = await Assert.ThrowsAsync<BusinessException>(() =>
            stateMachine.TransitionAsync(
                order.CustomerOrderId,
                new OrderTransitionContext
                {
                    Trigger = OrderTransitionTrigger.PaymentCallback,
                    ActorType = OrderActorType.PaymentSystem,
                    Metadata = { ["amount"] = "250", ["currency"] = "IRR" }
                }));

        Assert.Equal("ORDER_PAYMENT_NOT_CONFIRMED", badAmount.Code);
        Assert.Equal("ORDER_PAYMENT_NOT_CONFIRMED", missingReference.Code);
        Assert.Equal(0, await db.OrderStatusHistories.CountAsync(x => x.OrderId == order.CustomerOrderId));
    }

    [Fact]
    public async Task OrderState_RefundCompleted_UpdatesPaymentStatusAndAuditHistory()
    {
        await using var db = _fixture.CreateDbContext();
        var order = await SeedOrderAsync(
            db,
            CustomerOrderStatus.Cancelled,
            paymentStatus: "Paid",
            totalAmount: 500m);
        var stateMachine = CreateStateMachine(db);

        var result = await stateMachine.TransitionAsync(
            order.CustomerOrderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.RefundCompleted,
                ActorType = OrderActorType.InternalSystem,
                ActorUserId = "finance-test",
                Reason = "Refund completed.",
                IdempotencyKey = $"refund-completed-{Guid.NewGuid():N}",
                Metadata = { ["paymentStatus"] = "Refunded" }
            });

        var saved = await db.CustomerOrders
            .AsNoTracking()
            .SingleAsync(x => x.CustomerOrderId == order.CustomerOrderId);
        var history = await db.OrderStatusHistories
            .AsNoTracking()
            .SingleAsync(x =>
                x.OrderId == order.CustomerOrderId &&
                x.Trigger == OrderTransitionTrigger.RefundCompleted);

        Assert.Equal(CustomerOrderStatus.Cancelled, result.ToStatus);
        Assert.Equal("Refunded", saved.PaymentStatus);
        Assert.Equal("Paid", history.PaymentStatusBefore);
        Assert.Equal("Refunded", history.PaymentStatusAfter);
    }

    [Fact]
    public async Task OrderState_PaymentCallback_CapturesInventoryOnceWhenRepeated()
    {
        await using var db = _fixture.CreateDbContext();
        var productId = await SeedProductWithStockAsync(db, 5m);
        var order = await SeedOrderWithItemAsync(db, productId, 2m, totalAmount: 100m);
        var inventory = _fixture.CreateService(db);

        await inventory.CreateAsync(
            new CreateInventoryReservationRequestDto
            {
                OrderId = order.CustomerOrderId,
                IdempotencyKey = $"order:{order.CustomerOrderId}:hold:{Guid.NewGuid():N}",
                Items = [new CreateInventoryReservationItemDto { ProductId = productId, Quantity = 2m }]
            },
            order.UserId,
            order.UserId);

        var stateMachine = CreateStateMachine(db, inventory);
        var key = $"payment-callback-{Guid.NewGuid():N}";
        var context = new OrderTransitionContext
        {
            Trigger = OrderTransitionTrigger.PaymentCallback,
            ActorType = OrderActorType.PaymentSystem,
            ExternalReference = $"txn-{Guid.NewGuid():N}",
            IdempotencyKey = key,
            Metadata = { ["amount"] = "100", ["currency"] = "IRR" }
        };

        var first = await stateMachine.TransitionAsync(order.CustomerOrderId, context);
        var second = await stateMachine.TransitionAsync(order.CustomerOrderId, context);

        var lot = await db.InventoryLots.AsNoTracking().SingleAsync(x => x.ProductId == productId);
        var reservation = await db.InventoryReservations.AsNoTracking().SingleAsync(x => x.OrderId == order.CustomerOrderId);
        var historyCount = await db.OrderStatusHistories.CountAsync(x => x.OrderId == order.CustomerOrderId);

        Assert.False(first.IsIdempotentReplay);
        Assert.True(second.IsIdempotentReplay);
        Assert.Equal(3m, lot.QtyOnHand);
        Assert.Equal(0m, lot.ReservedQuantity);
        Assert.Equal(InventoryReservationStatus.Captured, reservation.Status);
        Assert.Equal(1, historyCount);
    }

    [Fact]
    public async Task OrderState_Cancellation_ReleasesInventoryOnceWhenRepeated()
    {
        await using var db = _fixture.CreateDbContext();
        var productId = await SeedProductWithStockAsync(db, 5m);
        var order = await SeedOrderWithItemAsync(db, productId, 2m, totalAmount: 100m);
        var inventory = _fixture.CreateService(db);

        await inventory.CreateAsync(
            new CreateInventoryReservationRequestDto
            {
                OrderId = order.CustomerOrderId,
                IdempotencyKey = $"order:{order.CustomerOrderId}:hold:{Guid.NewGuid():N}",
                Items = [new CreateInventoryReservationItemDto { ProductId = productId, Quantity = 2m }]
            },
            order.UserId,
            order.UserId);

        var stateMachine = CreateStateMachine(db, inventory);
        var context = new OrderTransitionContext
        {
            Trigger = OrderTransitionTrigger.CustomerCancellation,
            ActorType = OrderActorType.Customer,
            ActorUserId = order.UserId,
            Reason = "Customer requested cancellation.",
            IdempotencyKey = $"cancel-{Guid.NewGuid():N}"
        };

        await stateMachine.TransitionAsync(order.CustomerOrderId, context);
        await stateMachine.TransitionAsync(order.CustomerOrderId, context);

        var lot = await db.InventoryLots.AsNoTracking().SingleAsync(x => x.ProductId == productId);
        var reservation = await db.InventoryReservations.AsNoTracking().SingleAsync(x => x.OrderId == order.CustomerOrderId);
        Assert.Equal(5m, lot.QtyOnHand);
        Assert.Equal(0m, lot.ReservedQuantity);
        Assert.Equal(InventoryReservationStatus.Released, reservation.Status);
        Assert.Equal(1, await db.OrderStatusHistories.CountAsync(x => x.OrderId == order.CustomerOrderId));
    }

    [Fact]
    public async Task OrderState_PaidOrder_IsProtectedFromCancellationAndExpiration()
    {
        await using var db = _fixture.CreateDbContext();
        var paid = await SeedOrderAsync(db, paymentStatus: "Paid", expiresAtUtc: DateTime.UtcNow.AddMinutes(-5));
        var stateMachine = CreateStateMachine(db);

        var cancel = await Assert.ThrowsAsync<BusinessException>(() =>
            stateMachine.TransitionAsync(
                paid.CustomerOrderId,
                new OrderTransitionContext
                {
                    Trigger = OrderTransitionTrigger.CustomerCancellation,
                    ActorType = OrderActorType.Customer,
                    ActorUserId = paid.UserId,
                    Reason = "cancel paid"
                }));

        var expire = await Assert.ThrowsAsync<BusinessException>(() =>
            stateMachine.TransitionAsync(
                paid.CustomerOrderId,
                new OrderTransitionContext
                {
                    Trigger = OrderTransitionTrigger.OrderExpired,
                    ActorType = OrderActorType.BackgroundJob,
                    Reason = "expired"
                }));

        Assert.Equal("ORDER_MANUAL_REVIEW_REQUIRED", cancel.Code);
        Assert.Equal("ORDER_TRANSITION_NOT_ALLOWED", expire.Code);
        Assert.Equal(0, await db.OrderStatusHistories.CountAsync(x => x.OrderId == paid.CustomerOrderId));
    }

    [Fact]
    public async Task OrderState_ManualReviewApproved_ReturnsToSubmitted()
    {
        await using var db = _fixture.CreateDbContext();
        var order = await SeedOrderAsync(db, CustomerOrderStatus.Failed, "Paid");
        var stateMachine = CreateStateMachine(db);

        await stateMachine.TransitionAsync(
            order.CustomerOrderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.ManualReviewRequested,
                ActorType = OrderActorType.Admin,
                Reason = "ambiguous failure"
            });

        await stateMachine.TransitionAsync(
            order.CustomerOrderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.ManualReviewApproved,
                ActorType = OrderActorType.Admin,
                Reason = "approved"
            });

        var saved = await db.CustomerOrders.AsNoTracking().SingleAsync(x => x.CustomerOrderId == order.CustomerOrderId);
        Assert.Equal(CustomerOrderStatus.Submitted, saved.Status);
        Assert.Equal(2, saved.StateVersion);
        Assert.Null(saved.ManualReviewReason);
    }

    [Fact]
    public async Task OrderState_AdministrativeOverride_IsLimitedAndAudited()
    {
        await using var db = _fixture.CreateDbContext();
        var order = await SeedOrderAsync(db, CustomerOrderStatus.Submitted, "Pending");
        var stateMachine = CreateStateMachine(db);

        var forbiddenAnyToAny = await Assert.ThrowsAsync<BusinessException>(() =>
            stateMachine.TransitionAsync(
                order.CustomerOrderId,
                new OrderTransitionContext
                {
                    Trigger = OrderTransitionTrigger.AdministrativeOverride,
                    ActorType = OrderActorType.Admin,
                    IsAdministrativeOverride = true,
                    Reason = "unsafe override",
                    Metadata = { ["toStatus"] = CustomerOrderStatus.Delivered.ToString() }
                }));

        var allowed = await stateMachine.TransitionAsync(
            order.CustomerOrderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.AdministrativeOverride,
                ActorType = OrderActorType.Admin,
                IsAdministrativeOverride = true,
                Reason = "send to review",
                Metadata = { ["toStatus"] = CustomerOrderStatus.ManualReview.ToString() }
            });

        var history = await db.OrderStatusHistories.AsNoTracking().SingleAsync(x => x.OrderId == order.CustomerOrderId);
        Assert.Equal("ORDER_TRANSITION_NOT_ALLOWED", forbiddenAnyToAny.Code);
        Assert.Equal(CustomerOrderStatus.ManualReview, allowed.ToStatus);
        Assert.True(history.IsAdministrativeOverride);
        Assert.Equal("send to review", history.Reason);
    }

    [Fact]
    public async Task OrderState_FulfillmentFailureAndRetry_AreTrackedAndLimited()
    {
        await using var db = _fixture.CreateDbContext();
        var order = await SeedOrderAsync(db, CustomerOrderStatus.Processing, "Paid");
        var stateMachine = CreateStateMachine(db);

        await stateMachine.TransitionAsync(
            order.CustomerOrderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.FulfillmentFailed,
                ActorType = OrderActorType.FulfillmentSystem,
                Reason = "warehouse timeout",
                FailureCode = "TIMEOUT"
            });

        for (var i = 0; i < 3; i++)
        {
            await stateMachine.TransitionAsync(
                order.CustomerOrderId,
                new OrderTransitionContext
                {
                    Trigger = OrderTransitionTrigger.FulfillmentRetry,
                    ActorType = OrderActorType.Admin,
                    Reason = $"retry {i + 1}"
                });

            if (i < 2)
            {
                await stateMachine.TransitionAsync(
                    order.CustomerOrderId,
                    new OrderTransitionContext
                    {
                        Trigger = OrderTransitionTrigger.FulfillmentFailed,
                        ActorType = OrderActorType.FulfillmentSystem,
                        Reason = $"failed again {i + 1}",
                        FailureCode = "RETRY_FAILED"
                    });
            }
        }

        await stateMachine.TransitionAsync(
            order.CustomerOrderId,
            new OrderTransitionContext
            {
                Trigger = OrderTransitionTrigger.FulfillmentFailed,
                ActorType = OrderActorType.FulfillmentSystem,
                Reason = "failed after max retry",
                FailureCode = "MAX"
            });

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            stateMachine.TransitionAsync(
                order.CustomerOrderId,
                new OrderTransitionContext
                {
                    Trigger = OrderTransitionTrigger.FulfillmentRetry,
                    ActorType = OrderActorType.Admin,
                    Reason = "retry over limit"
                }));

        var saved = await db.CustomerOrders.AsNoTracking().SingleAsync(x => x.CustomerOrderId == order.CustomerOrderId);
        Assert.Equal("ORDER_FULFILLMENT_RETRY_NOT_ALLOWED", ex.Code);
        Assert.Equal(3, saved.FulfillmentRetryCount);
        Assert.Equal("MAX", saved.LastFulfillmentFailureCode);
    }

    [Fact]
    public async Task OrderState_PaymentCallbackAndExpirationConcurrent_OnlyOneSucceeds()
    {
        var productId = await SeedProductWithStockInNewContextAsync(5m);
        int orderId;
        string userId;
        await using (var seedDb = _fixture.CreateDbContext())
        {
            var order = await SeedOrderWithItemAsync(seedDb, productId, 2m, 100m, DateTime.UtcNow.AddMinutes(-5));
            orderId = order.CustomerOrderId;
            userId = order.UserId!;
            var inventory = _fixture.CreateService(seedDb);
            await inventory.CreateAsync(
                new CreateInventoryReservationRequestDto
                {
                    OrderId = orderId,
                    IdempotencyKey = $"order:{orderId}:hold:{Guid.NewGuid():N}",
                    Items = [new CreateInventoryReservationItemDto { ProductId = productId, Quantity = 2m }]
                },
                userId,
                userId);
        }

        async Task<bool> PayAsync()
        {
            await using var db = _fixture.CreateDbContext();
            var stateMachine = CreateStateMachine(db, _fixture.CreateService(db));
            try
            {
                await stateMachine.TransitionAsync(
                    orderId,
                    new OrderTransitionContext
                    {
                        Trigger = OrderTransitionTrigger.PaymentCallback,
                        ActorType = OrderActorType.PaymentSystem,
                        ExternalReference = $"txn-{Guid.NewGuid():N}",
                        IdempotencyKey = $"pay-{Guid.NewGuid():N}",
                        Metadata = { ["amount"] = "100", ["currency"] = "IRR" }
                    });
                return true;
            }
            catch (BusinessException)
            {
                return false;
            }
        }

        async Task<bool> ExpireAsync()
        {
            await using var db = _fixture.CreateDbContext();
            var stateMachine = CreateStateMachine(db, _fixture.CreateService(db));
            try
            {
                await stateMachine.TransitionAsync(
                    orderId,
                    new OrderTransitionContext
                    {
                        Trigger = OrderTransitionTrigger.OrderExpired,
                        ActorType = OrderActorType.BackgroundJob,
                        Reason = "expired",
                        IdempotencyKey = $"expire-{Guid.NewGuid():N}"
                    });
                return true;
            }
            catch (BusinessException)
            {
                return false;
            }
        }

        var results = await Task.WhenAll(PayAsync(), ExpireAsync());
        await using var verifyDb = _fixture.CreateDbContext();
        var saved = await verifyDb.CustomerOrders.AsNoTracking().SingleAsync(x => x.CustomerOrderId == orderId);
        var historyCount = await verifyDb.OrderStatusHistories.CountAsync(x => x.OrderId == orderId);

        Assert.Equal(1, results.Count(x => x));
        Assert.Equal(1, historyCount);
        Assert.True(
            saved is { PaymentStatus: "Paid", Status: CustomerOrderStatus.Submitted } ||
            saved.Status == CustomerOrderStatus.Expired);
    }

    [Fact]
    public void OrderState_Architecture_ProductionStatusAssignmentsStayCentralized()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../"));
        var productionFiles = Directory.EnumerateFiles(Path.Combine(root, "UserApi"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}"))
            .Where(path => !path.EndsWith($"{Path.DirectorySeparatorChar}OrderStateMachine.cs", StringComparison.Ordinal))
            .Where(path => !path.EndsWith($"{Path.DirectorySeparatorChar}CustomerOrder.cs", StringComparison.Ordinal))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}Core{Path.DirectorySeparatorChar}Models{Path.DirectorySeparatorChar}DTOs{Path.DirectorySeparatorChar}Orders{Path.DirectorySeparatorChar}"))
            .ToList();

        var violations = productionFiles
            .SelectMany(path => File.ReadLines(path).Select((line, index) => new { path, line, lineNumber = index + 1 }))
            .Where(x =>
                Regex.IsMatch(x.line, @"\border\.Status\s*(?<!=)=(?!=)") ||
                Regex.IsMatch(x.line, @"\.Status\s*(?<!=)=(?!=)\s*CustomerOrderStatus") ||
                Regex.IsMatch(x.line, @"\border\.PaymentStatus\s*(?<!=)=(?!=)"))
            .Select(x => $"{Path.GetRelativePath(root, x.path)}:{x.lineNumber}:{x.line.Trim()}")
            .ToList();

        Assert.True(violations.Count == 0, "Direct order status assignments found outside OrderStateMachine: " + string.Join(" | ", violations));
    }

    private static IOrderStateMachine CreateStateMachine(ApiDbContext db, IInventoryReservationService? inventory = null) =>
        new OrderStateMachine(db, inventory ?? new FakeInventoryReservationService(), NullLogger<OrderStateMachine>.Instance);

    private static async Task<CustomerOrder> SeedOrderAsync(
        ApiDbContext db,
        CustomerOrderStatus status = CustomerOrderStatus.Submitted,
        string paymentStatus = "Pending",
        decimal totalAmount = 1000m,
        DateTime? expiresAtUtc = null)
    {
        var userId = $"order-user-{Guid.NewGuid():N}";
        db.Users.Add(new ApplicationUser
        {
            Id = userId,
            UserName = $"{userId}@example.com",
            NormalizedUserName = $"{userId}@example.com".ToUpperInvariant(),
            Email = $"{userId}@example.com",
            NormalizedEmail = $"{userId}@example.com".ToUpperInvariant()
        });
        var order = new CustomerOrder
        {
            UserId = userId,
            ReceiverName = "Test",
            ReceiverLastName = "User",
            ReceiverCellNumber = "09120000000",
            ReceiverAddress = "Test address",
            ReceiverZipCode = "1234567890",
            GeoNameId = "1",
            Status = status,
            PaymentStatus = paymentStatus,
            TotalAmount = totalAmount,
            TotalValue = totalAmount,
            CreatedAt = DateTime.UtcNow,
            CurrentStateChangedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = expiresAtUtc
        };

        db.CustomerOrders.Add(order);
        await db.SaveChangesAsync();
        return order;
    }

    private static async Task SeedPaidWalletTransactionAsync(ApiDbContext db, CustomerOrder order)
    {
        var userId = order.UserId!;
        var walletId = $"wallet-{Guid.NewGuid():N}";
        var intentId = Guid.NewGuid();
        var attemptId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();

        db.Wallets.Add(new Wallet
        {
            Id = walletId,
            UserId = userId,
            Balance = order.TotalAmount
        });
        await db.SaveChangesAsync();

        db.PaymentIntents.Add(new PaymentIntent
        {
            PaymentIntentId = intentId,
            OrderId = order.CustomerOrderId,
            UserId = userId,
            Method = "Wallet",
            Amount = order.TotalAmount,
            Currency = order.Currency,
            Status = PaymentIntentStatus.Succeeded,
            IdempotencyKey = $"intent-{paymentId:N}",
            CompletedAtUtc = DateTime.UtcNow
        });
        db.PaymentAttempts.Add(new PaymentAttempt
        {
            PaymentAttemptId = attemptId,
            PaymentIntentId = intentId,
            AttemptNumber = 1,
            Provider = "InternalWallet",
            ProviderAttemptReference = $"provider-{paymentId:N}",
            Status = PaymentAttemptStatus.Verified,
            Amount = order.TotalAmount,
            Currency = order.Currency,
            IdempotencyKey = $"attempt-{paymentId:N}",
            VerifiedAtUtc = DateTime.UtcNow
        });
        db.PaymentTransactions.Add(new PaymentTransaction
        {
            PaymentTransactionId = paymentId,
            PaymentIntentId = intentId,
            PaymentAttemptId = attemptId,
            OrderId = order.CustomerOrderId,
            UserId = userId,
            WalletId = walletId,
            Method = "Wallet",
            Status = PaymentTransactionStatus.Verified,
            Amount = order.TotalAmount,
            Currency = order.Currency,
            IdempotencyKey = $"payment-{paymentId:N}",
            ProviderReference = $"provider-{paymentId:N}",
            VerifiedAtUtc = DateTime.UtcNow
        });
        db.WalletLedgerEntries.Add(new WalletLedgerEntry
        {
            WalletId = walletId,
            UserId = userId,
            PaymentTransactionId = paymentId,
            Direction = WalletLedgerDirection.Debit,
            Amount = order.TotalAmount,
            BalanceAfter = 0,
            Currency = order.Currency,
            EntryType = "OrderPayment",
            ReferenceType = nameof(CustomerOrder),
            ReferenceId = order.CustomerOrderId.ToString(),
            IdempotencyKey = $"payment-debit-{paymentId:N}",
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    private async Task<int> SeedProductWithStockInNewContextAsync(decimal quantity)
    {
        await using var db = _fixture.CreateDbContext();
        return await SeedProductWithStockAsync(db, quantity);
    }

    private static async Task<int> SeedProductWithStockAsync(ApiDbContext db, decimal quantity)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var category = new Category { Name = $"order-cat-{suffix}", Name_fa = $"order-cat-fa-{suffix}" };
        var unit = new Unit { Name = $"order-unit-{suffix}", Name_fa = $"order-unit-fa-{suffix}", Symbol = "pc" };
        var store = new Store { Name = $"order-store-{suffix}", Name_fa = $"order-store-fa-{suffix}" };
        db.Categories.Add(category);
        db.Units.Add(unit);
        db.Stores.Add(store);
        await db.SaveChangesAsync();

        var product = new Product
        {
            SKU = $"ORDER-SKU-{suffix}",
            NameFa = $"Order Product {suffix}",
            CategoryId = category.CategoryId,
            UnitId = unit.UnitId,
            IsActive = true
        };
        db.Products.Add(product);
        await db.SaveChangesAsync();

        db.InventoryLots.Add(new InventoryLot
        {
            ProductId = product.ProductId,
            StoreId = store.StoreId,
            QtyOnHand = quantity,
            ReservedQuantity = 0m,
            ReceivedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return product.ProductId;
    }

    private static async Task<CustomerOrder> SeedOrderWithItemAsync(
        ApiDbContext db,
        int productId,
        decimal quantity,
        decimal totalAmount,
        DateTime? expiresAtUtc = null)
    {
        var order = await SeedOrderAsync(db, totalAmount: totalAmount, expiresAtUtc: expiresAtUtc);
        order.Items.Add(new CustomerOrderItem
        {
            ProductId = productId,
            ProductCode = "order-snapshot",
            ProductName = "order-snapshot",
            ProductNameSnapshot = "order-snapshot",
            ProductSkuSnapshot = "order-snapshot",
            Count = quantity,
            UnitPrice = totalAmount / quantity,
            OrderItemValue = totalAmount / quantity,
            TotalPrice = totalAmount
        });
        await db.SaveChangesAsync();
        return order;
    }

    private sealed class FakeInventoryReservationService : IInventoryReservationService
    {
        public Task<InventoryReservationResponseDto> CreateAsync(CreateInventoryReservationRequestDto request, string? userId, string? createdBy, CancellationToken ct = default) =>
            Task.FromResult(new InventoryReservationResponseDto());

        public Task<InventoryReservationResponseDto> CaptureForPaidOrderAsync(int orderId, string paymentTransactionId, CancellationToken ct = default) =>
            Task.FromResult(new InventoryReservationResponseDto { OrderId = orderId, Status = InventoryReservationStatus.Captured });

        public Task<InventoryReservationResponseDto> ReleaseAsync(long reservationId, string reason, string? userId, bool requireOwnership, CancellationToken ct = default) =>
            Task.FromResult(new InventoryReservationResponseDto { InventoryReservationId = reservationId, Status = InventoryReservationStatus.Released });

        public Task<int> ReleaseExpiredBatchAsync(int batchSize, CancellationToken ct = default) => Task.FromResult(0);

        public Task<InventoryReservationResponseDto?> GetAsync(long reservationId, string? userId, bool requireOwnership, CancellationToken ct = default) =>
            Task.FromResult<InventoryReservationResponseDto?>(null);

        public Task<InventoryReservationResponseDto?> GetByOrderAsync(int orderId, string? userId, bool requireOwnership, CancellationToken ct = default) =>
            Task.FromResult<InventoryReservationResponseDto?>(null);

        public Task<PagedInventoryReservationResponseDto> QueryAsync(InventoryReservationQueryDto query, CancellationToken ct = default) =>
            Task.FromResult(new PagedInventoryReservationResponseDto());
    }
}
