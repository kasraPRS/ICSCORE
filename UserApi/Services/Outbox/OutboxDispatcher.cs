using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.Interfaces.Outbox;
using UserApi.Core.Models.Outbox;
using UserApi.Data;
using UserApi.Services.Observability;

namespace UserApi.Services.Outbox;

public sealed class OutboxDispatcher : IOutboxDispatcher
{
    private readonly ApiDbContext _db;
    private readonly IReadOnlyDictionary<string, IOutboxEventHandler> _handlers;
    private readonly OutboxOptions _options;
    private readonly ILogger<OutboxDispatcher> _logger;
    private readonly OperationalTelemetry? _telemetry;
    private readonly string _dispatcherId = $"{Environment.MachineName}:{Guid.NewGuid():N}";

    public OutboxDispatcher(
        ApiDbContext db,
        IEnumerable<IOutboxEventHandler> handlers,
        IOptions<OutboxOptions> options,
        ILogger<OutboxDispatcher> logger,
        OperationalTelemetry? telemetry = null)
    {
        _db = db;
        _handlers = handlers.ToDictionary(x => x.EventType, StringComparer.OrdinalIgnoreCase);
        _options = options.Value;
        _logger = logger;
        _telemetry = telemetry;
    }

    public async Task<int> DispatchBatchAsync(CancellationToken ct = default)
    {
        if (!_options.Enabled)
            return 0;

        var now = DateTime.UtcNow;
        await RecoverExpiredLeasesAsync(now, ct);
        await LeaseAvailableMessagesAsync(now, ct);

        var leasedIds = await _db.OutboxMessages
            .AsNoTracking()
            .Where(x => x.LockedBy == _dispatcherId && x.Status == OutboxMessageStatus.Processing)
            .OrderBy(x => x.Priority)
            .ThenBy(x => x.CreatedAtUtc)
            .Take(_options.BatchSize)
            .Select(x => x.Id)
            .ToListAsync(ct);

        var processed = 0;
        foreach (var messageId in leasedIds)
        {
            var message = await _db.OutboxMessages
                .FirstAsync(x => x.Id == messageId, ct);
            await ProcessOneAsync(message, ct);
            processed++;
        }

        return processed;
    }

    public async Task<int> CleanupPublishedAsync(CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(-Math.Max(1, _options.RetentionDays));
        return await _db.OutboxMessages
            .Where(x => x.Status == OutboxMessageStatus.Published && x.PublishedAtUtc < cutoff)
            .ExecuteDeleteAsync(ct);
    }

    private async Task RecoverExpiredLeasesAsync(DateTime now, CancellationToken ct)
    {
        await _db.OutboxMessages
            .Where(x => x.Status == OutboxMessageStatus.Processing && x.LockExpiresAtUtc < now)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, OutboxMessageStatus.RetryScheduled)
                .SetProperty(x => x.NextAttemptAtUtc, now)
                .SetProperty(x => x.LockedBy, (string?)null)
                .SetProperty(x => x.LockedAtUtc, (DateTime?)null)
                .SetProperty(x => x.LockExpiresAtUtc, (DateTime?)null)
                .SetProperty(x => x.LastErrorCode, "OUTBOX_LEASE_EXPIRED")
                .SetProperty(x => x.LastErrorMessage, "Dispatcher lease expired before completion."),
                ct);
    }

    private async Task LeaseAvailableMessagesAsync(DateTime now, CancellationToken ct)
    {
        var leaseUntil = now.AddSeconds(Math.Max(5, _options.LeaseSeconds));
        await _db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "OutboxMessages"
            SET "Status" = 1,
                "LockedBy" = {_dispatcherId},
                "LockedAtUtc" = {now},
                "LockExpiresAtUtc" = {leaseUntil}
            WHERE "Id" IN (
                SELECT "Id"
                FROM "OutboxMessages"
                WHERE (
                    "Status" = 0
                    AND "AvailableAtUtc" <= {now}
                ) OR (
                    "Status" = 3
                    AND COALESCE("NextAttemptAtUtc", "AvailableAtUtc") <= {now}
                )
                ORDER BY "Priority", "CreatedAtUtc"
                FOR UPDATE SKIP LOCKED
                LIMIT {_options.BatchSize}
            )
            """, ct);
    }

    private async Task ProcessOneAsync(OutboxMessage message, CancellationToken ct)
    {
        message.AttemptCount++;
        message.LastAttemptAtUtc = DateTime.UtcNow;
        message.LastErrorCode = null;
        message.LastErrorMessage = null;
        await _db.SaveChangesAsync(ct);

        if (!_handlers.TryGetValue(message.EventType, out var handler))
        {
            await MarkDeadLetteredAsync(message, "OUTBOX_HANDLER_NOT_FOUND", $"No handler registered for {message.EventType}.", ct);
            return;
        }

        var duplicate = await _db.InboxMessages
            .AnyAsync(x => x.EventId == message.EventId && x.Consumer == handler.Consumer, ct);
        if (duplicate)
        {
            await MarkPublishedAsync(message, ct);
            return;
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(ct);
        try
        {
            _db.InboxMessages.Add(new InboxMessage
            {
                EventId = message.EventId,
                EventType = message.EventType,
                Consumer = handler.Consumer,
                IdempotencyKey = message.IdempotencyKey,
                CorrelationId = message.CorrelationId,
                ProcessedAtUtc = DateTime.UtcNow
            });
            await _db.SaveChangesAsync(ct);

            await handler.HandleAsync(message, ct);
            await MarkPublishedAsync(message, ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(ct);
            _db.ChangeTracker.Clear();
            var fresh = await _db.OutboxMessages.FirstAsync(x => x.Id == message.Id, ct);
            await ScheduleFailureAsync(fresh, ex, ct);
        }
    }

    private async Task MarkPublishedAsync(OutboxMessage message, CancellationToken ct)
    {
        message.Status = OutboxMessageStatus.Published;
        message.PublishedAtUtc = DateTime.UtcNow;
        message.LockedBy = null;
        message.LockedAtUtc = null;
        message.LockExpiresAtUtc = null;
        message.NextAttemptAtUtc = null;
        await _db.SaveChangesAsync(ct);
        _telemetry?.RecordOutboxPublished();
        _logger.LogInformation("OutboxMessagePublished EventId={EventId} EventType={EventType} CorrelationId={CorrelationId} Attempts={AttemptCount}",
            message.EventId, message.EventType, message.CorrelationId, message.AttemptCount);
    }

    private async Task ScheduleFailureAsync(OutboxMessage message, Exception ex, CancellationToken ct)
    {
        var retryable = IsRetryable(ex);
        var errorCode = ex is Core.Exceptions.BusinessException business ? business.Code : ex.GetType().Name;
        var errorMessage = Sanitize(ex.Message);

        if (!retryable || message.AttemptCount >= message.MaxAttempts)
        {
            await MarkDeadLetteredAsync(message, errorCode, errorMessage, ct);
            return;
        }

        var delay = TimeSpan.FromSeconds(Math.Min(3600, Math.Pow(2, Math.Max(0, message.AttemptCount)) * 5));
        message.Status = OutboxMessageStatus.RetryScheduled;
        message.NextAttemptAtUtc = DateTime.UtcNow.Add(delay);
        message.FailedAtUtc = DateTime.UtcNow;
        message.LastErrorCode = errorCode;
        message.LastErrorMessage = errorMessage;
        message.LockedBy = null;
        message.LockedAtUtc = null;
        message.LockExpiresAtUtc = null;
        await _db.SaveChangesAsync(ct);
        _telemetry?.RecordOutboxRetry();

        _logger.LogWarning(ex, "OutboxMessageRetryScheduled EventId={EventId} EventType={EventType} Attempt={AttemptCount} NextAttemptAtUtc={NextAttemptAtUtc} CorrelationId={CorrelationId}",
            message.EventId, message.EventType, message.AttemptCount, message.NextAttemptAtUtc, message.CorrelationId);
    }

    private async Task MarkDeadLetteredAsync(OutboxMessage message, string errorCode, string errorMessage, CancellationToken ct)
    {
        message.Status = OutboxMessageStatus.DeadLettered;
        message.FailedAtUtc = DateTime.UtcNow;
        message.DeadLetteredAtUtc = DateTime.UtcNow;
        message.LastErrorCode = errorCode;
        message.LastErrorMessage = Sanitize(errorMessage);
        message.LockedBy = null;
        message.LockedAtUtc = null;
        message.LockExpiresAtUtc = null;
        await _db.SaveChangesAsync(ct);
        _telemetry?.RecordOutboxDeadLetter();
        _logger.LogError("OutboxMessageDeadLettered EventId={EventId} EventType={EventType} ErrorCode={ErrorCode} CorrelationId={CorrelationId}",
            message.EventId, message.EventType, errorCode, message.CorrelationId);
    }

    private static bool IsRetryable(Exception ex)
    {
        if (ex is HttpRequestException or TaskCanceledException or TimeoutException)
            return true;

        if (ex is InvalidOperationException invalid &&
            (invalid.Message.Contains(" 408:", StringComparison.Ordinal) ||
             invalid.Message.Contains(" 429:", StringComparison.Ordinal) ||
             invalid.Message.Contains(" 5", StringComparison.Ordinal)))
        {
            return true;
        }

        return ex is not Core.Exceptions.BusinessException;
    }

    private static string Sanitize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";

        var trimmed = value.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return trimmed.Length <= 1000 ? trimmed : trimmed[..1000];
    }
}
