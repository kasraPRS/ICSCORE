using System.Security.Cryptography;
using System.Text;
using UserApi.Configurations.Options;
using UserApi.Services.Icsco;

namespace UserApi.Tests;

public sealed class IcscoWebhookReceiverTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
    private const string Secret = "webhook-test-secret";

    [Fact]
    public void Validate_AcceptsTheExactIcscoSignatureFormat()
    {
        const string payload = "{\"event\":\"catalog.product.updated\"}";
        const long timestamp = 1_800_000_000;
        var request = new IcscoWebhookRequest(Guid.NewGuid().ToString(), "ir.icsco.catalog.product-updated.v1",
            timestamp.ToString(System.Globalization.CultureInfo.InvariantCulture), Sign(timestamp, payload), payload, "trace-1");

        Assert.True(IcscoWebhookReceiver.TryValidate(request, Options(), Now, out _));
    }

    [Fact]
    public void Validate_RejectsReplayAndInvalidSignature()
    {
        const string payload = "{}";
        var expired = new IcscoWebhookRequest(Guid.NewGuid().ToString(), "ir.icsco.catalog.product-updated.v1",
            "1799999000", Sign(1_799_999_000, payload), payload, null);
        var tampered = new IcscoWebhookRequest(Guid.NewGuid().ToString(), "ir.icsco.catalog.product-updated.v1",
            "1800000000", "v1=" + new string('0', 64), payload, null);

        Assert.False(IcscoWebhookReceiver.TryValidate(expired, Options(), Now, out _));
        Assert.False(IcscoWebhookReceiver.TryValidate(tampered, Options(), Now, out _));
    }

    private static IcscoWebhookOptions Options() => new()
    {
        Enabled = true,
        SigningSecret = Secret,
        MaximumClockSkewSeconds = 300
    };

    private static string Sign(long timestamp, string payload) => "v1=" + Convert.ToHexString(
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret), Encoding.UTF8.GetBytes($"{timestamp}.{payload}")))
        .ToLowerInvariant();
}
