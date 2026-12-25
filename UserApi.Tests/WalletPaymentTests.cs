using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using UserApi.Configurations.Options;
using UserApi.Core.Interfaces.Inventory;
using UserApi.Core.Interfaces.Orders;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs.Inventory;
using UserApi.Core.Models.Inventory;
using UserApi.Core.Models.DTOs.Payments;
using UserApi.Core.Models.Orders;
using UserApi.Core.Models.Payments;
using UserApi.Services.Outbox;
using UserApi.Services.Orders;
using UserApi.Services.Payments;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class WalletPaymentTests
{
    private readonly PostgresFixture _fixture;

    public WalletPaymentTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task CompleteRefundAsync_SupportsPartialThenFullRefundWithBalancedLedger()
    {
        var seeded = await SeedPaidOrderAsync(1_000m, 300m, 700m);

        await using (var firstDb = _fixture.CreateDbContext())
        {
            var service = CreateService(firstDb);
            await service.CompleteRefundAsync(
                seeded.OrderId,
                seeded.FirstRefundId,
                new CompleteWalletRefundRequestDto { IdempotencyKey = $"partial-{seeded.RunId}" },
                "admin",
                seeded.RunId);
        }

        await using (var verifyPartial = _fixture.CreateDbContext())
        {
            var payment = await verifyPartial.PaymentTransactions
                .AsNoTracking()
                .SingleAsync(x => x.PaymentTransactionId == seeded.PaymentId);
            var wallet = await verifyPartial.Wallets
                .AsNoTracking()
                .SingleAsync(x => x.Id == seeded.WalletId);
            Assert.Equal(PaymentTransactionStatus.PartiallyRefunded, payment.Status);
            Assert.Equal(300m, payment.RefundedAmount);
            Assert.Equal(300m, wallet.Balance);
            Assert.Equal(
                "PartiallyRefunded",
                await verifyPartial.CustomerOrders
                    .Where(x => x.CustomerOrderId == seeded.OrderId)
                    .Select(x => x.PaymentStatus)
                    .SingleAsync());
        }

        await using (var secondDb = _fixture.CreateDbContext())
        {
            var service = CreateService(secondDb);
            await service.CompleteRefundAsync(
                seeded.OrderId,
                seeded.SecondRefundId,
                new CompleteWalletRefundRequestDto { IdempotencyKey = $"full-{seeded.RunId}" },
                "admin",
                seeded.RunId);
        }

        await using var verifyFull = _fixture.CreateDbContext();
        var finalPayment = await verifyFull.PaymentTransactions
            .AsNoTracking()
            .SingleAsync(x => x.PaymentTransactionId == seeded.PaymentId);
        var finalWallet = await verifyFull.Wallets
            .AsNoTracking()
            .SingleAsync(x => x.Id == seeded.WalletId);
        var refundCredits = await verifyFull.WalletLedgerEntries
            .AsNoTracking()
            .Where(x =>
                x.PaymentTransactionId == seeded.PaymentId &&
                x.Direction == WalletLedgerDirection.Credit)
            .OrderBy(x => x.WalletLedgerEntryId)
            .ToListAsync();

        Assert.Equal(PaymentTransactionStatus.Refunded, finalPayment.Status);
        Assert.Equal(1_000m, finalPayment.RefundedAmount);
        Assert.Equal(1_000m, finalWallet.Balance);
        Assert.Equal([300m, 700m], refundCredits.Select(x => x.Amount).ToArray());
        Assert.All(refundCredits, entry => Assert.Equal(WalletLedgerDirection.Credit, entry.Direction));
        Assert.Equal(
            2,
            await verifyFull.OutboxMessages.CountAsync(
                x => x.EventType == OutboxEventTypes.RefundCompleted &&
                     x.AggregateId == seeded.PaymentId.ToString("N")));
    }

    [Fact]
    public async Task CompleteRefundAsync_ConcurrentReplay_CreditsWalletExactlyOnce()
    {
        var seeded = await SeedPaidOrderAsync(500m, 500m);
        var idempotencyKey = $"concurrent-refund-{seeded.RunId}";

        async Task CompleteAsync()
        {
            await using var db = _fixture.CreateDbContext();
            await CreateService(db).CompleteRefundAsync(
                seeded.OrderId,
                seeded.FirstRefundId,
                new CompleteWalletRefundRequestDto { IdempotencyKey = idempotencyKey },
                "admin",
                seeded.RunId);
        }

        await Task.WhenAll(CompleteAsync(), CompleteAsync());

        await using var verify = _fixture.CreateDbContext();
        var wallet = await verify.Wallets
            .AsNoTracking()
            .SingleAsync(x => x.Id == seeded.WalletId);
        var credits = await verify.WalletLedgerEntries.CountAsync(
            x => x.OrderRefundId == seeded.FirstRefundId);

        Assert.Equal(500m, wallet.Balance);
        Assert.Equal(1, credits);
        Assert.Equal(
            1,
            await verify.OutboxMessages.CountAsync(
                x => x.IdempotencyKey == $"refund:{seeded.FirstRefundId}:completed"));
    }

    [Fact]
    public async Task WalletLedger_DatabaseRejectsUpdateAndDelete()
    {
        var seeded = await SeedPaidOrderAsync(100m, 100m);
        await using var db = _fixture.CreateDbContext();
        await CreateService(db).CompleteRefundAsync(
            seeded.OrderId,
            seeded.FirstRefundId,
            new CompleteWalletRefundRequestDto { IdempotencyKey = $"immutable-{seeded.RunId}" },
            "admin",
            seeded.RunId);

        var update = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "WalletLedgerEntries"
                SET "Amount" = 1
                WHERE "OrderRefundId" = {seeded.FirstRefundId}
                """));
        Assert.Equal(PostgresErrorCodes.RaiseException, update.SqlState);

        var delete = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"""
                DELETE FROM "WalletLedgerEntries"
                WHERE "OrderRefundId" = {seeded.FirstRefundId}
                """));
        Assert.Equal(PostgresErrorCodes.RaiseException, delete.SqlState);
    }

    [Fact]
    public async Task CompleteRefundAsync_ConcurrentDifferentRefunds_SettleWithinReservedCeiling()
    {
        var seeded = await SeedPaidOrderAsync(1_000m, 700m, 300m);

        async Task CompleteAsync(long refundId, string key)
        {
            await using var db = _fixture.CreateDbContext();
            await CreateService(db).CompleteRefundAsync(
                seeded.OrderId,
                refundId,
                new CompleteWalletRefundRequestDto { IdempotencyKey = key },
                "admin",
                seeded.RunId);
        }

        var results = await Task.WhenAll(
            CaptureAsync(() => CompleteAsync(seeded.FirstRefundId, $"limit-a-{seeded.RunId}")),
            CaptureAsync(() => CompleteAsync(seeded.SecondRefundId, $"limit-b-{seeded.RunId}")));

        Assert.All(results, result => Assert.Null(result));

        await using var verify = _fixture.CreateDbContext();
        var payment = await verify.PaymentTransactions
            .AsNoTracking()
            .SingleAsync(x => x.PaymentTransactionId == seeded.PaymentId);
        var wallet = await verify.Wallets
            .AsNoTracking()
            .SingleAsync(x => x.Id == seeded.WalletId);
        Assert.Equal(1_000m, payment.RefundedAmount);
        Assert.Equal(1_000m, wallet.Balance);
        Assert.Equal(
            2,
            await verify.WalletLedgerEntries.CountAsync(
                x => x.PaymentTransactionId == seeded.PaymentId &&
                     x.Direction == WalletLedgerDirection.Credit));
    }

    [Fact]
    public async Task OrderRefund_DatabaseRejectsAggregateOverPayment()
    {
        var seeded = await SeedPaidOrderAsync(1_000m, 700m);
        await using var db = _fixture.CreateDbContext();

        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO "OrderRefunds" (
                    "OrderId",
                    "PaymentTransactionId",
                    "Amount",
                    "Currency",
                    "Status",
                    "IdempotencyKey",
                    "CreatedAtUtc")
                VALUES (
                    {seeded.OrderId},
                    {seeded.PaymentId},
                    400,
                    'IRR',
                    1,
                    {($"direct-over-refund-{seeded.RunId}")},
                    CURRENT_TIMESTAMP);
                """));

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal("CK_OrderRefunds_Aggregate_Ceiling", error.ConstraintName);
    }

    [Fact]
    public async Task OrderRefund_OneHundredConcurrentInserts_NeverExceedPayment()
    {
        var seeded = await SeedPaidOrderAsync(100m, 1m);

        async Task<Exception?> InsertAsync(int attempt)
        {
            try
            {
                await using var db = _fixture.CreateDbContext();
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                    INSERT INTO "OrderRefunds" (
                        "OrderId",
                        "PaymentTransactionId",
                        "Amount",
                        "Currency",
                        "Status",
                        "IdempotencyKey",
                        "CreatedAtUtc")
                    VALUES (
                        {seeded.OrderId},
                        {seeded.PaymentId},
                        1,
                        'IRR',
                        1,
                        {($"refund-race-{seeded.RunId}-{attempt}")},
                        CURRENT_TIMESTAMP);
                    """);
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        var outcomes = await Task.WhenAll(
            Enumerable.Range(0, 100).Select(InsertAsync));

        Assert.Equal(99, outcomes.Count(outcome => outcome is null));
        var rejected = Assert.Single(outcomes.OfType<PostgresException>());
        Assert.Equal(PostgresErrorCodes.CheckViolation, rejected.SqlState);
        Assert.Equal("CK_OrderRefunds_Aggregate_Ceiling", rejected.ConstraintName);

        await using var verify = _fixture.CreateDbContext();
        var payment = await verify.PaymentTransactions
            .AsNoTracking()
            .SingleAsync(x => x.PaymentTransactionId == seeded.PaymentId);
        var effectiveTotal = await verify.OrderRefunds
            .Where(x =>
                x.PaymentTransactionId == seeded.PaymentId &&
                (x.Status == OrderRefundStatus.Requested ||
                 x.Status == OrderRefundStatus.Processing ||
                 x.Status == OrderRefundStatus.Completed))
            .SumAsync(x => x.Amount);

        Assert.Equal(100m, payment.EffectiveRefundAmount);
        Assert.Equal(100m, effectiveTotal);
        Assert.True(effectiveTotal <= payment.Amount);
    }

    [Fact]
    public async Task Wallet_DatabaseRejectsDirectBalanceMutation()
    {
        var seeded = await SeedPaidOrderAsync(100m, 100m);
        await using var db = _fixture.CreateDbContext();

        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE "Wallets"
                SET "Balance" = "Balance" + 1
                WHERE "Id" = {seeded.WalletId};
                """));

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal("CK_Wallets_Balance_LedgerControlled", error.ConstraintName);
    }

    [Fact]
    public async Task FinancialGraph_DatabaseRejectsCrossAggregateMutations()
    {
        var seeded = await SeedPaidOrderAsync(100m, 10m);

        await using (var attemptDb = _fixture.CreateDbContext())
        {
            var attemptId = await attemptDb.PaymentTransactions
                .Where(x => x.PaymentTransactionId == seeded.PaymentId)
                .Select(x => x.PaymentAttemptId)
                .SingleAsync();
            var error = await Assert.ThrowsAsync<PostgresException>(() =>
                attemptDb.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                    UPDATE "PaymentAttempts"
                    SET "Amount" = "Amount" + 1
                    WHERE "PaymentAttemptId" = {attemptId};
                    """));
            Assert.Equal("CK_PaymentAttempts_Intent_Coherent", error.ConstraintName);
        }

        await using (var paymentDb = _fixture.CreateDbContext())
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() =>
                paymentDb.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                    UPDATE "PaymentTransactions"
                    SET "OrderId" = "OrderId" + 1
                    WHERE "PaymentTransactionId" = {seeded.PaymentId};
                    """));
            Assert.Equal("CK_PaymentTransactions_Graph_Coherent", error.ConstraintName);
        }

        await using (var ledgerDb = _fixture.CreateDbContext())
        {
            var otherUserId = $"ledger-mismatch-{seeded.RunId}";
            ledgerDb.Users.Add(new ApplicationUser
            {
                Id = otherUserId,
                UserName = $"{otherUserId}@example.com",
                Email = $"{otherUserId}@example.com"
            });
            await ledgerDb.SaveChangesAsync();

            var error = await Assert.ThrowsAsync<PostgresException>(() =>
                ledgerDb.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                    INSERT INTO "WalletLedgerEntries" (
                        "WalletId",
                        "UserId",
                        "PaymentTransactionId",
                        "Direction",
                        "Amount",
                        "BalanceAfter",
                        "Currency",
                        "EntryType",
                        "ReferenceType",
                        "ReferenceId",
                        "IdempotencyKey",
                        "CreatedAtUtc")
                    VALUES (
                        {seeded.WalletId},
                        {otherUserId},
                        {seeded.PaymentId},
                        1,
                        100,
                        0,
                        'IRR',
                        'OrderPayment',
                        'CustomerOrder',
                        {seeded.OrderId.ToString()},
                        {($"mismatch-{seeded.RunId}")},
                        CURRENT_TIMESTAMP);
                    """));
            Assert.Equal("CK_WalletLedgerEntries_WalletUser_Coherent", error.ConstraintName);
        }
    }

    [Fact]
    public async Task FinancialReconciliation_AfterRefundFlow_ReportsZeroMismatch()
    {
        var seeded = await SeedPaidOrderAsync(100m, 40m, 60m);

        await using (var firstDb = _fixture.CreateDbContext())
        {
            await CreateService(firstDb).CompleteRefundAsync(
                seeded.OrderId,
                seeded.FirstRefundId,
                new CompleteWalletRefundRequestDto { IdempotencyKey = $"reconcile-a-{seeded.RunId}" },
                "admin",
                seeded.RunId);
        }

        await using (var secondDb = _fixture.CreateDbContext())
        {
            await CreateService(secondDb).CompleteRefundAsync(
                seeded.OrderId,
                seeded.SecondRefundId,
                new CompleteWalletRefundRequestDto { IdempotencyKey = $"reconcile-b-{seeded.RunId}" },
                "admin",
                seeded.RunId);
        }

        await using var verify = _fixture.CreateDbContext();
        var walletMismatch = await verify.Database.SqlQueryRaw<int>(
            """
            SELECT COUNT(*)::integer AS "Value"
            FROM "Wallets" AS w
            LEFT JOIN (
                SELECT
                    "WalletId",
                    SUM(CASE "Direction" WHEN 2 THEN "Amount" ELSE -"Amount" END) AS balance
                FROM "WalletLedgerEntries"
                GROUP BY "WalletId"
            ) AS l ON l."WalletId" = w."Id"
            WHERE w."Id" = {0}
              AND w."Balance" <> COALESCE(l.balance, 0)
            """,
            seeded.WalletId)
            .SingleAsync();
        var refundMismatch = await verify.Database.SqlQueryRaw<int>(
            """
            SELECT COUNT(*)::integer AS "Value"
            FROM "PaymentTransactions" AS p
            WHERE p."PaymentTransactionId" = {0}
              AND (
                  p."RefundedAmount" <> COALESCE((
                      SELECT SUM(r."Amount")
                      FROM "OrderRefunds" AS r
                      WHERE r."PaymentTransactionId" = p."PaymentTransactionId"
                        AND r."Status" = 3), 0)
                  OR p."EffectiveRefundAmount" <> COALESCE((
                      SELECT SUM(r."Amount")
                      FROM "OrderRefunds" AS r
                      WHERE r."PaymentTransactionId" = p."PaymentTransactionId"
                        AND r."Status" IN (1, 2, 3)), 0)
              )
            """,
            seeded.PaymentId)
            .SingleAsync();

        Assert.Equal(0, walletMismatch);
        Assert.Equal(0, refundMismatch);
    }

    [Fact]
    public async Task PaidOrder_DatabaseRejectsFinancialSnapshotMutation()
    {
        var seeded = await SeedPaidOrderAsync(1_000m, 100m);
        await using var db = _fixture.CreateDbContext();

        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "CustomerOrders"
                SET "GrandTotal" = "GrandTotal" + 1
                WHERE "CustomerOrderId" = {seeded.OrderId}
                """));

        Assert.Equal(PostgresErrorCodes.RaiseException, error.SqlState);
    }

    private async Task<SeededPayment> SeedPaidOrderAsync(
        decimal amount,
        decimal firstRefundAmount,
        decimal? secondRefundAmount = null)
    {
        var runId = Guid.NewGuid().ToString("N");
        var userId = $"wallet-payment-{runId}";
        var walletId = $"wallet-{runId}";
        var paymentId = Guid.NewGuid();
        var intentId = Guid.NewGuid();
        var attemptId = Guid.NewGuid();

        await using var db = _fixture.CreateDbContext();
        db.Users.Add(new ApplicationUser
        {
            Id = userId,
            UserName = $"{userId}@example.com",
            Email = $"{userId}@example.com"
        });
        db.Wallets.Add(new Wallet { Id = walletId, UserId = userId, Balance = amount });
        var order = new CustomerOrder
        {
            UserId = userId,
            ReceiverName = "Test",
            ReceiverLastName = "User",
            ReceiverCellNumber = "09120000000",
            ReceiverAddress = "Test address",
            ReceiverZipCode = "1234567890",
            GeoNameId = "test",
            TotalAmount = amount,
            TotalValue = amount,
            GrandTotal = amount,
            Currency = "IRR",
            PaymentStatus = "Paid",
            PaymentTransactionId = paymentId.ToString("N"),
            PaidAt = DateTime.UtcNow,
            Status = CustomerOrderStatus.Cancelled
        };
        db.CustomerOrders.Add(order);
        await db.SaveChangesAsync();

        db.PaymentIntents.Add(new PaymentIntent
        {
            PaymentIntentId = intentId,
            OrderId = order.CustomerOrderId,
            UserId = userId,
            Method = "Wallet",
            Amount = amount,
            Currency = "IRR",
            Status = PaymentIntentStatus.Succeeded,
            IdempotencyKey = $"intent-{runId}",
            CompletedAtUtc = DateTime.UtcNow
        });
        db.PaymentAttempts.Add(new PaymentAttempt
        {
            PaymentAttemptId = attemptId,
            PaymentIntentId = intentId,
            AttemptNumber = 1,
            Provider = "InternalWallet",
            ProviderAttemptReference = $"provider-{runId}",
            Status = PaymentAttemptStatus.Verified,
            Amount = amount,
            Currency = "IRR",
            IdempotencyKey = $"attempt-{runId}",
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
            Amount = amount,
            Currency = "IRR",
            IdempotencyKey = $"payment-{runId}",
            ProviderReference = $"provider-{runId}",
            VerifiedAtUtc = DateTime.UtcNow
        });
        db.WalletLedgerEntries.Add(new WalletLedgerEntry
        {
            WalletId = walletId,
            UserId = userId,
            PaymentTransactionId = paymentId,
            Direction = WalletLedgerDirection.Debit,
            Amount = amount,
            BalanceAfter = 0,
            Currency = "IRR",
            EntryType = "OrderPayment",
            ReferenceType = nameof(CustomerOrder),
            ReferenceId = order.CustomerOrderId.ToString(),
            IdempotencyKey = $"payment-debit-{runId}",
            CreatedAtUtc = DateTime.UtcNow
        });
        var firstRefund = new OrderRefund
        {
            OrderId = order.CustomerOrderId,
            PaymentTransactionId = paymentId,
            Amount = firstRefundAmount,
            Currency = "IRR",
            Status = OrderRefundStatus.Requested,
            IdempotencyKey = $"request-1-{runId}"
        };
        db.OrderRefunds.Add(firstRefund);

        OrderRefund? secondRefund = null;
        if (secondRefundAmount is not null)
        {
            secondRefund = new OrderRefund
            {
                OrderId = order.CustomerOrderId,
                PaymentTransactionId = paymentId,
                Amount = secondRefundAmount.Value,
                Currency = "IRR",
                Status = OrderRefundStatus.Requested,
                IdempotencyKey = $"request-2-{runId}"
            };
            db.OrderRefunds.Add(secondRefund);
        }

        await db.SaveChangesAsync();
        return new SeededPayment(
            runId,
            walletId,
            paymentId,
            order.CustomerOrderId,
            firstRefund.OrderRefundId,
            secondRefund?.OrderRefundId ?? 0);
    }

    private static WalletPaymentService CreateService(UserApi.Data.ApiDbContext db) =>
        new(
            db,
            new OutboxWriter(
                db,
                new HttpContextAccessor(),
                Options.Create(new OutboxOptions())),
            new OrderStateMachine(
                db,
                new NoopInventoryReservationService(),
                NullLogger<OrderStateMachine>.Instance));

    private static async Task<Exception?> CaptureAsync(Func<Task> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private sealed class NoopInventoryReservationService : IInventoryReservationService
    {
        public Task<InventoryReservationResponseDto> CreateAsync(
            CreateInventoryReservationRequestDto request,
            string? userId,
            string? createdBy,
            CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<InventoryReservationResponseDto?> GetAsync(
            long reservationId,
            string? userId,
            bool requireOwnership,
            CancellationToken ct = default) =>
            Task.FromResult<InventoryReservationResponseDto?>(null);

        public Task<InventoryReservationResponseDto?> GetByOrderAsync(
            int orderId,
            string? userId,
            bool requireOwnership,
            CancellationToken ct = default) =>
            Task.FromResult<InventoryReservationResponseDto?>(null);

        public Task<PagedInventoryReservationResponseDto> QueryAsync(
            InventoryReservationQueryDto query,
            CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<InventoryReservationResponseDto> CaptureForPaidOrderAsync(
            int orderId,
            string paymentTransactionId,
            CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<InventoryReservationResponseDto> ReleaseAsync(
            long reservationId,
            string reason,
            string? userId,
            bool requireOwnership,
            CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<int> ReleaseExpiredBatchAsync(
            int batchSize,
            CancellationToken ct = default) =>
            Task.FromResult(0);
    }

    private sealed record SeededPayment(
        string RunId,
        string WalletId,
        Guid PaymentId,
        int OrderId,
        long FirstRefundId,
        long SecondRefundId);
}
