using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;

namespace UserApi.Services.Icsco;

public sealed class IcscoProviderClient : IIcscoProviderClient, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;
    private readonly IcscoOptions _options;
    private readonly SemaphoreSlim _tokenGate = new(1, 1);
    private string? _accessToken;
    private DateTimeOffset _expiresAt;

    public IcscoProviderClient(HttpClient http, IOptions<IcscoOptions> options)
    {
        _http = http;
        _options = options.Value;
        IdentityAccess = Resource("identity"); CustomerProfiles = Resource("customers");
        FinancialReference = Resource("financial-reference"); ProductCatalog = Resource("catalog");
        Merchandising = Resource("merchandising"); Pricing = Resource("pricing");
        Inventory = Resource("inventory"); Delivery = Resource("delivery");
        Orders = Resource("orders");
        Fulfillment = Resource("fulfillment"); Payments = Resource("payments");
        Refunds = Resource("refunds"); Wallet = Resource("wallet"); Notifications = Resource("notifications");
        Modules = Resource("modules");
    }

    public IcscoResource IdentityAccess { get; }
    public IcscoResource CustomerProfiles { get; }
    public IcscoResource FinancialReference { get; }
    public IcscoResource ProductCatalog { get; }
    public IcscoResource Merchandising { get; }
    public IcscoResource Pricing { get; }
    public IcscoResource Inventory { get; }
    public IcscoResource Delivery { get; }
    public IcscoResource Orders { get; }
    public IcscoResource Fulfillment { get; }
    public IcscoResource Payments { get; }
    public IcscoResource Refunds { get; }
    public IcscoResource Wallet { get; }
    public IcscoResource Notifications { get; }
    public IcscoResource Modules { get; }

    internal async Task<TResponse?> SendAsync<TRequest, TResponse>(HttpMethod method, string route, TRequest? body,
        string? idempotencyKey, string? correlationId, CancellationToken cancellationToken)
    {
        if (!_options.Enabled) throw new InvalidOperationException("The ICSCO provider integration is disabled.");
        using var request = new HttpRequestMessage(method, route);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetTokenAsync(cancellationToken));
        request.Headers.TryAddWithoutValidation("X-Correlation-ID", string.IsNullOrWhiteSpace(correlationId) ?
            Guid.NewGuid().ToString("N") : correlationId);
        if (method != HttpMethod.Get && method != HttpMethod.Head)
            request.Headers.TryAddWithoutValidation("Idempotency-Key", string.IsNullOrWhiteSpace(idempotencyKey) ?
                Guid.NewGuid().ToString("N") : idempotencyKey);
        if (body is not null) request.Content = JsonContent.Create(body, options: JsonOptions);
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new IcscoProviderException(response.StatusCode, responseBody,
                response.Headers.TryGetValues("X-Correlation-ID", out var values) ? values.FirstOrDefault() : null);
        return string.IsNullOrWhiteSpace(responseBody) ? default : JsonSerializer.Deserialize<TResponse>(responseBody, JsonOptions);
    }

    private IcscoResource Resource(string route) => new(this, route);

    private async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        if (_accessToken is not null && _expiresAt.AddSeconds(-_options.RefreshBeforeExpirySeconds) > now)
            return _accessToken;
        await _tokenGate.WaitAsync(cancellationToken);
        try
        {
            now = DateTimeOffset.UtcNow;
            if (_accessToken is not null && _expiresAt.AddSeconds(-_options.RefreshBeforeExpirySeconds) > now)
                return _accessToken;
            using var request = new HttpRequestMessage(HttpMethod.Post, "connect/token");
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(
                Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture,
                    $"{_options.ClientId}:{_options.ClientSecret}"))));
            request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["scope"] = string.Join(' ', _options.Scopes.Order(StringComparer.Ordinal)),
            });
            using var response = await _http.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new IcscoProviderException(response.StatusCode, responseBody, null);
            using var document = JsonDocument.Parse(responseBody);
            _accessToken = document.RootElement.GetProperty("access_token").GetString() ??
                throw new InvalidOperationException("ICSCO token response did not include an access token.");
            var expiresIn = document.RootElement.TryGetProperty("expires_in", out var expires) ? expires.GetInt32() : 300;
            _expiresAt = now.AddSeconds(Math.Max(1, expiresIn)); return _accessToken;
        }
        finally { _tokenGate.Release(); }
    }

    public void Dispose() => _tokenGate.Dispose();
}
