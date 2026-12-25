using System.Text.Json;

namespace UserApi.Services.Icsco;

public interface IIcscoProviderClient
{
    IcscoResource IdentityAccess { get; }
    IcscoResource CustomerProfiles { get; }
    IcscoResource FinancialReference { get; }
    IcscoResource ProductCatalog { get; }
    IcscoResource Merchandising { get; }
    IcscoResource Pricing { get; }
    IcscoResource Inventory { get; }
    IcscoResource Delivery { get; }
    IcscoResource Orders { get; }
    IcscoResource Fulfillment { get; }
    IcscoResource Payments { get; }
    IcscoResource Refunds { get; }
    IcscoResource Wallet { get; }
    IcscoResource Notifications { get; }
    IcscoResource Modules { get; }
}

public sealed class IcscoResource
{
    private readonly IcscoProviderClient _client;
    private readonly string _baseRoute;

    internal IcscoResource(IcscoProviderClient client, string route)
    {
        _client = client;
        _baseRoute = $"api/v1/{route}";
    }

    public Task<T?> GetAsync<T>(string relativeRoute = "", string? correlationId = null,
        CancellationToken cancellationToken = default) =>
        _client.SendAsync<object, T>(HttpMethod.Get, Route(relativeRoute), null, null, correlationId,
            cancellationToken);

    public Task<TResponse?> PostAsync<TRequest, TResponse>(string relativeRoute, TRequest request,
        string? idempotencyKey = null, string? correlationId = null,
        CancellationToken cancellationToken = default) =>
        _client.SendAsync<TRequest, TResponse>(HttpMethod.Post, Route(relativeRoute), request, idempotencyKey,
            correlationId, cancellationToken);

    public Task<TResponse?> PutAsync<TRequest, TResponse>(string relativeRoute, TRequest request,
        string? idempotencyKey = null, string? correlationId = null,
        CancellationToken cancellationToken = default) =>
        _client.SendAsync<TRequest, TResponse>(HttpMethod.Put, Route(relativeRoute), request, idempotencyKey,
            correlationId, cancellationToken);

    public Task<TResponse?> PatchAsync<TRequest, TResponse>(string relativeRoute, TRequest request,
        string? idempotencyKey = null, string? correlationId = null,
        CancellationToken cancellationToken = default) =>
        _client.SendAsync<TRequest, TResponse>(HttpMethod.Patch, Route(relativeRoute), request, idempotencyKey,
            correlationId, cancellationToken);

    public Task<JsonElement> DeleteAsync(string relativeRoute, string? idempotencyKey = null,
        string? correlationId = null, CancellationToken cancellationToken = default) =>
        _client.SendAsync<object, JsonElement>(HttpMethod.Delete, Route(relativeRoute), null, idempotencyKey,
            correlationId, cancellationToken);

    private string Route(string value) => string.IsNullOrWhiteSpace(value) ? _baseRoute :
        $"{_baseRoute}/{value.TrimStart('/')}";
}
