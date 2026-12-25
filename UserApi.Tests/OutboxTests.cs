using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.Interfaces.Outbox;
using UserApi.Core.Models.Outbox;
using UserApi.Data;
using UserApi.Services.Outbox;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class OutboxTests
{
    private readonly PostgresFixture _fixture;

    public OutboxTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task OutboxWriter_RollsBackWithBusinessTransaction()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearOutboxAsync(db);

        var writer = new OutboxWriter(
            db,
            new Microsoft.AspNetCore.Http.HttpContextAccessor(),
            Options.Create(new OutboxOptions()));

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await writer.EnqueueRefundCompletedAsync(
                new Core.Models.Payments.PaymentTransaction
                {
                    PaymentTransactionId = Guid.NewGuid(),
                    UserId = "customer-outbox"
                },
                new Core.Models.Orders.OrderRefund
                {
                    OrderRefundId = 71001,
                    OrderId = 71002,
                    Amount = 100m,
                    Currency = "IRR",
                    Status = Core.Models.Orders.OrderRefundStatus.Completed
                },
                "corr-rollback");

            await db.SaveChangesAsync();
            await transaction.RollbackAsync();
        }

        Assert.Equal(0, await db.OutboxMessages.CountAsync(x => x.CorrelationId == "corr-rollback"));
    }

    [Fact]
    public async Task Dispatcher_LeasesAndPublishesPendingMessage_WithInboxDeduplication()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearOutboxAsync(db);

        var handler = new CountingHandler("test.event.v1");
        db.OutboxMessages.Add(CreateMessage("test.event.v1", "corr-success"));
        await db.SaveChangesAsync();

        var dispatcher = CreateDispatcher(db, handler);
        var processed = await dispatcher.DispatchBatchAsync();

        var saved = await db.OutboxMessages.AsNoTracking().SingleAsync(x => x.CorrelationId == "corr-success");
        Assert.Equal(1, processed);
        Assert.Equal(1, handler.Calls);
        Assert.Equal(OutboxMessageStatus.Published, saved.Status);
        Assert.NotNull(saved.PublishedAtUtc);
        Assert.Equal(1, saved.AttemptCount);
        Assert.Equal(1, await db.InboxMessages.CountAsync(x => x.EventId == saved.EventId && x.Consumer == handler.Consumer));
    }

    [Fact]
    public async Task Dispatcher_RetryableFailure_SchedulesExponentialBackoff()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearOutboxAsync(db);

        var handler = new ThrowingHandler("test.retry.v1", new HttpRequestException("Fulfillment HTTP error 503: temporary"));
        db.OutboxMessages.Add(CreateMessage("test.retry.v1", "corr-retry"));
        await db.SaveChangesAsync();

        var dispatcher = CreateDispatcher(db, handler);
        await dispatcher.DispatchBatchAsync();

        var saved = await db.OutboxMessages.AsNoTracking().SingleAsync(x => x.CorrelationId == "corr-retry");
        Assert.Equal(OutboxMessageStatus.RetryScheduled, saved.Status);
        Assert.Equal(1, saved.AttemptCount);
        Assert.NotNull(saved.NextAttemptAtUtc);
        Assert.Null(saved.LockedBy);
        Assert.Equal("HttpRequestException", saved.LastErrorCode);
    }

    [Fact]
    public async Task Dispatcher_NonRetryableFailure_DeadLettersMessage()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearOutboxAsync(db);

        var handler = new ThrowingHandler("test.dead.v1", new InvalidOperationException("permanent mapping failure"));
        db.OutboxMessages.Add(CreateMessage("test.dead.v1", "corr-dead", maxAttempts: 1));
        await db.SaveChangesAsync();

        var dispatcher = CreateDispatcher(db, handler);
        await dispatcher.DispatchBatchAsync();

        var saved = await db.OutboxMessages.AsNoTracking().SingleAsync(x => x.CorrelationId == "corr-dead");
        Assert.Equal(OutboxMessageStatus.DeadLettered, saved.Status);
        Assert.Equal(1, saved.AttemptCount);
        Assert.NotNull(saved.DeadLetteredAtUtc);
        Assert.Null(saved.LockedBy);
    }

    [Fact]
    public async Task Dispatcher_PoisonMessage_DoesNotBlockOtherMessagesInBatch()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearOutboxAsync(db);

        var poison = CreateMessage("test.poison.v1", "corr-poison", maxAttempts: 1);
        poison.Priority = 0;
        var healthy = CreateMessage("test.healthy.v1", "corr-healthy");
        healthy.Priority = 1;
        db.OutboxMessages.AddRange(poison, healthy);
        await db.SaveChangesAsync();

        var healthyHandler = new CountingHandler("test.healthy.v1");
        var dispatcher = CreateDispatcher(
            db,
            new ThrowingHandler("test.poison.v1", new InvalidOperationException("poison payload")),
            healthyHandler);
        var processed = await dispatcher.DispatchBatchAsync();

        var states = await db.OutboxMessages
            .AsNoTracking()
            .ToDictionaryAsync(x => x.CorrelationId!, x => x.Status);
        Assert.Equal(2, processed);
        Assert.Equal(OutboxMessageStatus.DeadLettered, states["corr-poison"]);
        Assert.Equal(OutboxMessageStatus.Published, states["corr-healthy"]);
        Assert.Equal(1, healthyHandler.Calls);
    }

    [Fact]
    public async Task Dispatcher_RecoversExpiredLease_AndPublishesMessage()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearOutboxAsync(db);

        var message = CreateMessage("test.expired-lease.v1", "corr-expired-lease");
        message.Status = OutboxMessageStatus.Processing;
        message.LockedBy = "dead-worker";
        message.LockedAtUtc = DateTime.UtcNow.AddMinutes(-5);
        message.LockExpiresAtUtc = DateTime.UtcNow.AddMinutes(-4);
        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync();

        var handler = new CountingHandler(message.EventType);
        await CreateDispatcher(db, handler).DispatchBatchAsync();

        var saved = await db.OutboxMessages.AsNoTracking().SingleAsync(x => x.Id == message.Id);
        Assert.Equal(OutboxMessageStatus.Published, saved.Status);
        Assert.Null(saved.LockedBy);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Dispatcher_ExistingInboxEntry_PublishesWithoutReprocessing()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearOutboxAsync(db);

        var message = CreateMessage("test.duplicate.v1", "corr-dup");
        var handler = new CountingHandler("test.duplicate.v1");
        db.OutboxMessages.Add(message);
        db.InboxMessages.Add(new InboxMessage
        {
            EventId = message.EventId,
            EventType = message.EventType,
            Consumer = handler.Consumer,
            ProcessedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var dispatcher = CreateDispatcher(db, handler);
        await dispatcher.DispatchBatchAsync();

        var saved = await db.OutboxMessages.AsNoTracking().SingleAsync(x => x.CorrelationId == "corr-dup");
        Assert.Equal(0, handler.Calls);
        Assert.Equal(OutboxMessageStatus.Published, saved.Status);
    }

    [Fact]
    public async Task RefundCompleted_CurrentPayload_RemainsReadableByPreviousConsumerContract()
    {
        await using var db = _fixture.CreateDbContext();
        await ClearOutboxAsync(db);
        var paymentId = Guid.NewGuid();
        var writer = new OutboxWriter(
            db,
            new Microsoft.AspNetCore.Http.HttpContextAccessor(),
            Options.Create(new OutboxOptions()));

        var message = await writer.EnqueueRefundCompletedAsync(
            new Core.Models.Payments.PaymentTransaction
            {
                PaymentTransactionId = paymentId,
                UserId = "opaque-user-id",
                RefundedAmount = 75m
            },
            new Core.Models.Orders.OrderRefund
            {
                OrderRefundId = 501,
                OrderId = 601,
                Amount = 25m,
                Currency = "IRR",
                Status = Core.Models.Orders.OrderRefundStatus.Completed
            },
            "contract-correlation");

        Assert.NotNull(message);
        var legacyEnvelope = JsonSerializer.Deserialize<
            IntegrationEventEnvelope<LegacyRefundCompletedV0Payload>>(
                message!.PayloadJson,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.NotNull(legacyEnvelope);
        Assert.Equal(1, message.SchemaVersion);
        Assert.Equal(message.SchemaVersion, legacyEnvelope!.SchemaVersion);
        Assert.Equal(501, legacyEnvelope.Payload.RefundId);
        Assert.Equal(601, legacyEnvelope.Payload.OrderId);
        Assert.Equal(paymentId, legacyEnvelope.Payload.PaymentTransactionId);
        Assert.Equal(25m, legacyEnvelope.Payload.Amount);
        Assert.Equal("IRR", legacyEnvelope.Payload.Currency);
    }

    private static OutboxDispatcher CreateDispatcher(ApiDbContext db, params IOutboxEventHandler[] handlers) =>
        new(
            db,
            handlers,
            Options.Create(new OutboxOptions { BatchSize = 10, LeaseSeconds = 30, MaxAttempts = 3 }),
            NullLogger<OutboxDispatcher>.Instance);

    private static OutboxMessage CreateMessage(string eventType, string correlationId, int maxAttempts = 3) =>
        new()
        {
            EventType = eventType,
            Producer = "test",
            AggregateType = "TestAggregate",
            AggregateId = Guid.NewGuid().ToString("N"),
            Destination = "test",
            PayloadJson = "{}",
            Status = OutboxMessageStatus.Pending,
            AvailableAtUtc = DateTime.UtcNow.AddSeconds(-1),
            CreatedAtUtc = DateTime.UtcNow.AddSeconds(-1),
            OccurredAtUtc = DateTime.UtcNow.AddSeconds(-1),
            CorrelationId = correlationId,
            IdempotencyKey = $"idem:{correlationId}",
            MaxAttempts = maxAttempts
        };

    private static async Task ClearOutboxAsync(ApiDbContext db)
    {
        await db.InboxMessages.ExecuteDeleteAsync();
        await db.OutboxAdminAuditLogs.ExecuteDeleteAsync();
        await db.OutboxMessages.ExecuteDeleteAsync();
    }

    private sealed class CountingHandler(string eventType) : IOutboxEventHandler
    {
        public int Calls { get; private set; }
        public string EventType { get; } = eventType;
        public string Consumer => $"consumer:{EventType}";

        public Task HandleAsync(OutboxMessage message, CancellationToken ct = default)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingHandler(string eventType, Exception exception) : IOutboxEventHandler
    {
        public string EventType { get; } = eventType;
        public string Consumer => $"consumer:{EventType}";

        public Task HandleAsync(OutboxMessage message, CancellationToken ct = default) => throw exception;
    }

    // Frozen subset used by the previous audit consumer. New fields in the
    // current payload must remain additive so this contract keeps deserializing.
    private sealed record LegacyRefundCompletedV0Payload(
        long RefundId,
        int OrderId,
        Guid PaymentTransactionId,
        decimal Amount,
        string Currency);
}
