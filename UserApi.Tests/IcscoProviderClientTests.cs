using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Services.Icsco;

namespace UserApi.Tests;

public sealed class IcscoProviderClientTests
{
    [Fact]
    public async Task Consumer_UsesClientCredentialsCachesTokenAndForwardsReliabilityHeaders()
    {
        var handler = new RecordingHandler();
        using var http = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://icsco.example/")
        };
        using var client = new IcscoProviderClient(http, Options.Create(new IcscoOptions
        {
            Enabled = true,
            BaseUrl = "https://icsco.example/",
            ClientId = "icscore",
            ClientSecret = "test-secret",
            Scopes = ["icsco.catalog.read", "icsco.orders.write"]
        }));

        var first = await client.ProductCatalog.GetAsync<JsonElement>("products/sku-1", "correlation-1");
        var second = await client.Orders.PostAsync<object, JsonElement>(
            "", new { customerId = "customer-1" }, "idempotency-1", "correlation-2");

        Assert.Equal("ok", first.GetProperty("status").GetString());
        Assert.Equal("ok", second.GetProperty("status").GetString());
        Assert.Equal(1, handler.TokenRequests);
        Assert.Equal(2, handler.ApiRequests.Count);
        Assert.Equal("Bearer cached-token", handler.ApiRequests[0].Authorization);
        Assert.Equal("correlation-1", handler.ApiRequests[0].CorrelationId);
        Assert.Equal("idempotency-1", handler.ApiRequests[1].IdempotencyKey);
        Assert.Equal("/api/v1/catalog/products/sku-1", handler.ApiRequests[0].Path);
        Assert.Equal("/api/v1/orders", handler.ApiRequests[1].Path);
    }

    [Fact]
    public async Task Consumer_WhenDisabled_FailsBeforeNetworkCall()
    {
        var handler = new RecordingHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://icsco.example/") };
        using var client = new IcscoProviderClient(http, Options.Create(new IcscoOptions()));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.Wallet.GetAsync<JsonElement>("wallets/customer-1"));

        Assert.Contains("disabled", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, handler.TokenRequests);
        Assert.Empty(handler.ApiRequests);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public int TokenRequests { get; private set; }
        public List<RecordedRequest> ApiRequests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsolutePath == "/connect/token")
            {
                TokenRequests++;
                var form = await request.Content!.ReadAsStringAsync(cancellationToken);
                Assert.Contains("grant_type=client_credentials", form);
                Assert.Contains("scope=icsco.catalog.read+icsco.orders.write", form);
                Assert.StartsWith("Basic ", request.Headers.Authorization?.ToString());
                return Json(HttpStatusCode.OK, """{"access_token":"cached-token","expires_in":3600}""");
            }

            ApiRequests.Add(new RecordedRequest(
                request.RequestUri?.AbsolutePath ?? "",
                request.Headers.Authorization?.ToString(),
                Header(request, "X-Correlation-ID"),
                Header(request, "Idempotency-Key")));
            return Json(HttpStatusCode.OK, """{"status":"ok"}""");
        }

        private static string? Header(HttpRequestMessage request, string name) =>
            request.Headers.TryGetValues(name, out var values) ? values.SingleOrDefault() : null;

        private static HttpResponseMessage Json(HttpStatusCode statusCode, string body) => new(statusCode)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
    }

    private sealed record RecordedRequest(
        string Path,
        string? Authorization,
        string? CorrelationId,
        string? IdempotencyKey);
}
