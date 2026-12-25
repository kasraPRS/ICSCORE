using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using UserApi.Configurations.Options;
using UserApi.Core.Models.Outbox;
using UserApi.Data;

namespace UserApi.Services.Icsco;

public sealed class IcscoWebhookReceiver(
    ApiDbContext db,
    IOptions<IcscoWebhookOptions> options,
    TimeProvider timeProvider)
{
    public const string ConsumerName = "icsco-webhook";

    public async Task<IcscoWebhookReceipt> ReceiveAsync(IcscoWebhookRequest request, CancellationToken cancellationToken)
    {
        var configuration = options.Value;
        if (!configuration.Enabled)
            return IcscoWebhookReceipt.Disabled;

        if (!TryValidate(request, configuration, timeProvider.GetUtcNow(), out var eventId))
            return IcscoWebhookReceipt.Invalid;

        db.InboxMessages.Add(new InboxMessage
        {
            EventId = eventId,
            EventType = request.EventType,
            Consumer = ConsumerName,
            CorrelationId = request.CorrelationId,
            IdempotencyKey = eventId.ToString("N"),
            ProcessedAtUtc = DateTime.UtcNow
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return IcscoWebhookReceipt.Accepted;
        }
        catch (DbUpdateException exception) when (IsDuplicate(exception))
        {
            db.ChangeTracker.Clear();
            return IcscoWebhookReceipt.Duplicate;
        }
    }

    public static bool TryValidate(IcscoWebhookRequest request, IcscoWebhookOptions options,
        DateTimeOffset now, out Guid eventId)
    {
        eventId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(options.SigningSecret) ||
            string.IsNullOrWhiteSpace(request.EventType) ||
            !Guid.TryParse(request.EventId, out eventId) ||
            !long.TryParse(request.Timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var timestamp))
            return false;

        DateTimeOffset signedAt;
        try { signedAt = DateTimeOffset.FromUnixTimeSeconds(timestamp); }
        catch (ArgumentOutOfRangeException) { return false; }

        if (Math.Abs((now - signedAt).TotalSeconds) > options.MaximumClockSkewSeconds ||
            !TryGetSignatureBytes(request.Signature, out var supplied))
            return false;

        var payload = Encoding.UTF8.GetBytes($"{timestamp}.{request.Payload}");
        var key = Encoding.UTF8.GetBytes(options.SigningSecret);
        var expected = HMACSHA256.HashData(key, payload);
        return CryptographicOperations.FixedTimeEquals(expected, supplied);
    }

    private static bool TryGetSignatureBytes(string? signature, out byte[] bytes)
    {
        bytes = [];
        const string prefix = "v1=";
        if (string.IsNullOrWhiteSpace(signature) || !signature.StartsWith(prefix, StringComparison.Ordinal) ||
            signature.Length != prefix.Length + 64)
            return false;
        try
        {
            bytes = Convert.FromHexString(signature[prefix.Length..]);
            return bytes.Length == 32;
        }
        catch (FormatException) { return false; }
    }

    private static bool IsDuplicate(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}

public sealed record IcscoWebhookRequest(string EventId, string EventType, string Timestamp, string? Signature,
    string Payload, string? CorrelationId);

public enum IcscoWebhookReceipt { Accepted, Duplicate, Invalid, Disabled }
