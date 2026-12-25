using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Models.Outbox;
using UserApi.Data;

namespace UserApi.Controllers;

[ApiController]
[Route("api/admin/outbox")]
[Authorize(Roles = "Admin,Operator")]
public sealed class AdminOutboxController : ControllerBase
{
    private readonly ApiDbContext _db;

    public AdminOutboxController(ApiDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] OutboxMessageStatus? status,
        [FromQuery] string? eventType,
        [FromQuery] string? correlationId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = _db.OutboxMessages.AsNoTracking();
        if (status is not null)
            query = query.Where(x => x.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(eventType))
            query = query.Where(x => x.EventType == eventType);
        if (!string.IsNullOrWhiteSpace(correlationId))
            query = query.Where(x => x.CorrelationId == correlationId);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(x => x.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new
            {
                x.Id,
                x.EventId,
                x.EventType,
                x.AggregateType,
                x.AggregateId,
                x.Destination,
                x.Status,
                x.AttemptCount,
                x.MaxAttempts,
                x.AvailableAtUtc,
                x.NextAttemptAtUtc,
                x.LastAttemptAtUtc,
                x.PublishedAtUtc,
                x.DeadLetteredAtUtc,
                x.LastErrorCode,
                x.LastErrorMessage,
                x.CorrelationId,
                x.CausationId,
                x.IdempotencyKey,
                x.LockedBy,
                x.LockExpiresAtUtc,
                x.CreatedAtUtc
            })
            .ToListAsync(ct);

        return Ok(new { page, pageSize, total, items });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var message = await _db.OutboxMessages.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return message is null ? NotFound() : Ok(message);
    }

    [HttpPost("{id:guid}/replay")]
    public async Task<IActionResult> Replay(Guid id, [FromBody] OutboxReplayRequest request, CancellationToken ct)
    {
        var source = await _db.OutboxMessages.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (source is null)
            return NotFound();

        if (source.Status is not (OutboxMessageStatus.DeadLettered or OutboxMessageStatus.Cancelled))
            return BadRequest("Only dead-lettered or cancelled outbox messages can be replayed.");

        var replayEventId = Guid.NewGuid();
        var replayIdempotencyKey = $"{source.IdempotencyKey ?? source.Id.ToString("N")}:replay:{Guid.NewGuid():N}";
        var replay = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventId = replayEventId,
            EventType = source.EventType,
            Producer = source.Producer,
            AggregateType = source.AggregateType,
            AggregateId = source.AggregateId,
            AggregateVersion = source.AggregateVersion,
            Destination = source.Destination,
            PayloadJson = RewriteReplayPayload(source.PayloadJson, replayEventId, source.EventId, replayIdempotencyKey),
            HeadersJson = source.HeadersJson,
            ContentType = source.ContentType,
            SchemaVersion = source.SchemaVersion,
            Status = OutboxMessageStatus.Pending,
            Priority = source.Priority,
            OccurredAtUtc = DateTime.UtcNow,
            CreatedAtUtc = DateTime.UtcNow,
            AvailableAtUtc = request.AvailableAtUtc ?? DateTime.UtcNow,
            MaxAttempts = source.MaxAttempts,
            CorrelationId = source.CorrelationId ?? HttpContext.TraceIdentifier,
            CausationId = source.EventId.ToString("N"),
            IdempotencyKey = replayIdempotencyKey,
            TraceId = source.TraceId
        };

        _db.OutboxMessages.Add(replay);
        AddAudit(id, "replay", request.Reason, JsonSerializer.Serialize(new { replayMessageId = replay.Id, replay.EventId }));
        await _db.SaveChangesAsync(ct);
        return Ok(replay);
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] OutboxAdminRequest request, CancellationToken ct)
    {
        var message = await _db.OutboxMessages.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (message is null)
            return NotFound();

        if (message.Status == OutboxMessageStatus.Published)
            return BadRequest("Published messages cannot be cancelled.");

        message.Status = OutboxMessageStatus.Cancelled;
        message.LockedBy = null;
        message.LockedAtUtc = null;
        message.LockExpiresAtUtc = null;

        AddAudit(id, "cancel", request.Reason, null);
        await _db.SaveChangesAsync(ct);
        return Ok(message);
    }

    [HttpPost("cleanup")]
    public async Task<IActionResult> Cleanup([FromQuery] int retentionDays = 30, CancellationToken ct = default)
    {
        retentionDays = Math.Clamp(retentionDays, 1, 365);
        var cutoff = DateTime.UtcNow.AddDays(-retentionDays);
        var deleted = await _db.OutboxMessages
            .Where(x => x.Status == OutboxMessageStatus.Published && x.PublishedAtUtc < cutoff)
            .ExecuteDeleteAsync(ct);

        AddAudit(null, "cleanup", $"retentionDays={retentionDays}", JsonSerializer.Serialize(new { deleted }));
        await _db.SaveChangesAsync(ct);
        return Ok(new { deleted, retentionDays });
    }

    private void AddAudit(Guid? outboxMessageId, string action, string? reason, string? metadataJson)
    {
        _db.OutboxAdminAuditLogs.Add(new OutboxAdminAuditLog
        {
            OutboxMessageId = outboxMessageId,
            Action = action,
            ActorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
            CorrelationId = HttpContext.TraceIdentifier,
            Reason = reason,
            MetadataJson = metadataJson,
            CreatedAtUtc = DateTime.UtcNow
        });
    }

    private static string RewriteReplayPayload(string payloadJson, Guid eventId, Guid causationEventId, string idempotencyKey)
    {
        var node = JsonNode.Parse(payloadJson)?.AsObject();
        if (node is null)
            return payloadJson;

        node["eventId"] = eventId;
        node["causationId"] = causationEventId.ToString("N");
        node["idempotencyKey"] = idempotencyKey;
        node["occurredAtUtc"] = DateTime.UtcNow;
        return node.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }
}

public class OutboxAdminRequest
{
    public string? Reason { get; set; }
}

public sealed class OutboxReplayRequest : OutboxAdminRequest
{
    public DateTime? AvailableAtUtc { get; set; }
}
