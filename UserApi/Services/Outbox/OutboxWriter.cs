using System;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using UserApi.Configurations.Options;
using UserApi.Core.Interfaces.Outbox;
using UserApi.Core.Models.Orders;
using UserApi.Core.Models.Outbox;
using UserApi.Core.Models.Payments;
using UserApi.Data;
using UserApi.Core.Models.DTOs.Fleet;

namespace UserApi.Services.Outbox;

public sealed class OutboxWriter : IOutboxWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ApiDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly OutboxOptions _options;

    public OutboxWriter(
        ApiDbContext db,
        IHttpContextAccessor httpContextAccessor,
        Microsoft.Extensions.Options.IOptions<OutboxOptions> options)
    {
        _db = db;
        _httpContextAccessor = httpContextAccessor;
        _options = options.Value;
    }

    public async Task<OutboxMessage?> EnqueueRefundCompletedAsync(
        PaymentTransaction payment,
        OrderRefund refund,
        string? correlationId,
        CancellationToken ct = default)
    {
        var idempotencyKey = $"refund:{refund.OrderRefundId}:completed";
        if (await _db.OutboxMessages
                .AsNoTracking()
                .AnyAsync(x => x.IdempotencyKey == idempotencyKey, ct))
        {
            return null;
        }

        var now = DateTime.UtcNow;
        var eventId = Guid.NewGuid();
        var finalCorrelationId = NormalizeCorrelationId(correlationId)
            ?? NormalizeCorrelationId(_httpContextAccessor.HttpContext?.Request.Headers["X-Correlation-ID"].FirstOrDefault())
            ?? _httpContextAccessor.HttpContext?.TraceIdentifier
            ?? eventId.ToString("N");
        var payload = new RefundCompletedPayload(
            refund.OrderRefundId,
            refund.OrderId,
            payment.PaymentTransactionId,
            payment.UserId,
            refund.Amount,
            payment.RefundedAmount,
            refund.Currency,
            refund.Status.ToString());
        var envelope = new IntegrationEventEnvelope<RefundCompletedPayload>(
            eventId,
            OutboxEventTypes.RefundCompleted,
            1,
            now,
            "icscore.user-api",
            nameof(PaymentTransaction),
            payment.PaymentTransactionId.ToString("N"),
            null,
            finalCorrelationId,
            refund.OrderRefundId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            idempotencyKey,
            Activity.Current?.TraceId.ToString(),
            payload);

        var message = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventId = eventId,
            EventType = envelope.EventType,
            Producer = envelope.Producer,
            AggregateType = envelope.AggregateType,
            AggregateId = envelope.AggregateId,
            Destination = "finance.audit",
            PayloadJson = JsonSerializer.Serialize(envelope, JsonOptions),
            SchemaVersion = envelope.SchemaVersion,
            HeadersJson = JsonSerializer.Serialize(new Dictionary<string, string?>
            {
                ["X-Correlation-ID"] = finalCorrelationId,
                ["Idempotency-Key"] = idempotencyKey
            }, JsonOptions),
            Status = OutboxMessageStatus.Pending,
            Priority = 50,
            OccurredAtUtc = now,
            CreatedAtUtc = now,
            AvailableAtUtc = now,
            MaxAttempts = _options.MaxAttempts,
            CorrelationId = finalCorrelationId,
            CausationId = envelope.CausationId,
            IdempotencyKey = idempotencyKey,
            TraceId = envelope.TraceId
        };
        _db.OutboxMessages.Add(message);
        return message;
    }

    private static string? NormalizeCorrelationId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        if (trimmed.Length > 160)
            return trimmed[..160];

        return trimmed;
    }

    public async Task<OutboxMessage?> EnqueueMissionAssignmentAsync(
        MissionSnapshotDto snapshot,
        int eventVersion,
        string? correlationId,
        CancellationToken ct = default)
    {
        var aggregateId = snapshot.MissionId.ToString("N");
        var idempotencyKey = $"fleet:{aggregateId}{eventVersion}";
        if (await _db.OutboxMessages.AsNoTracking().AnyAsync(x => x.IdempotencyKey == idempotencyKey, ct))
            return null;

        var now = DateTime.UtcNow;
        var finalCorrelationId = NormalizeCorrelationId(correlationId)
            ?? NormalizeCorrelationId(_httpContextAccessor.HttpContext?.Request.Headers["X-Correlation-ID"].FirstOrDefault());

        var envelope = new IntegrationEventEnvelope<MissionSnapshotDto>(
            EventId: Guid.NewGuid(),
            EventType: OutboxEventTypes.OperationalAssignmentCompleted,
            SchemaVersion: 1,
            OccurredAtUtc: now,
            Producer: "icscore-user-api",
            AggregateType: "FleetMission",
            AggregateId: aggregateId,
            AggregateVersion: eventVersion,
            CorrelationId: finalCorrelationId,
            CausationId: null,
            IdempotencyKey: idempotencyKey,
            TraceId: Activity.Current?.TraceId.ToString(),
            Payload: snapshot);

        var message = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventId = envelope.EventId,
            EventType = envelope.EventType,
            Producer = envelope.Producer,
            AggregateType = envelope.AggregateType,
            AggregateId = envelope.AggregateId,
            AggregateVersion = envelope.AggregateVersion,
            Destination = "kivo.server",
            PayloadJson = JsonSerializer.Serialize(envelope, JsonOptions),
            HeadersJson = JsonSerializer.Serialize(new Dictionary<string, string?>
            {
                ["X-Correlation-ID"] = envelope.CorrelationId,
                ["Idempotency-Key"] = envelope.IdempotencyKey
            }, JsonOptions),
            SchemaVersion = envelope.SchemaVersion,
            Status = OutboxMessageStatus.Pending,
            Priority = 50,
            OccurredAtUtc = now,
            CreatedAtUtc = now,
            AvailableAtUtc = now,
            MaxAttempts = _options.MaxAttempts,
            CorrelationId = envelope.CorrelationId,
            IdempotencyKey = envelope.IdempotencyKey,
            TraceId = envelope.TraceId
        };
        _db.OutboxMessages.Add(message);
        return message;
    }
}
