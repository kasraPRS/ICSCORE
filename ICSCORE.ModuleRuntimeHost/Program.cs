using System.Text.Json;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
WebApplication app = builder.Build();

string? artifactDigest = Environment.GetEnvironmentVariable("MODULE_ARTIFACT_DIGEST");
string artifactPath = string.IsNullOrWhiteSpace(artifactDigest)
    ? "/opt/module/serviceability.json"
    : $"/opt/module/artifacts/sha256/{artifactDigest}/serviceability.json";
string artifactDirectory = string.IsNullOrWhiteSpace(artifactDigest)
    ? "/opt/module"
    : $"/opt/module/artifacts/sha256/{artifactDigest}";
string moduleStateDirectory = "/var/lib/icscore/module-state";
string moduleId = Environment.GetEnvironmentVariable("MODULE_ID") ?? "serviceability";
string healthArtifactPath = moduleId switch
{
    "catalog" => Path.Combine(artifactDirectory, "catalog.json"),
    "financial-reference" => Path.Combine(artifactDirectory, "financial-reference.json"),
    "pricing" => Path.Combine(artifactDirectory, "pricing.json"),
    _ => artifactPath
};
app.MapGet("/health", () => File.Exists(healthArtifactPath)
    ? Results.Ok(new { status = "healthy", moduleId = Environment.GetEnvironmentVariable("MODULE_ID"), version = Environment.GetEnvironmentVariable("MODULE_VERSION") })
    : Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Module artifact is unavailable."));

app.MapPost("/v1/serviceability/check", async (ServiceabilityRequest request, CancellationToken cancellationToken) =>
{
    if (!File.Exists(artifactPath)) return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Module artifact is unavailable.");
    await using FileStream stream = File.OpenRead(artifactPath);
    ServiceabilityRules? rules = await JsonSerializer.DeserializeAsync<ServiceabilityRules>(stream, cancellationToken: cancellationToken);
    if (rules is null) return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Module artifact is invalid.");
    bool inBounds = request.Latitude is >= -90 and <= 90 && request.Longitude is >= -180 and <= 180;
    return Results.Ok(new { isServiceable = inBounds, areaName = rules.AreaName ?? "ICSCORE Local Runtime", reasonCode = inBounds ? "LOCAL_MODULE" : "INVALID_COORDINATES", evaluatedAt = DateTimeOffset.UtcNow });
});

// Catalog modules are intentionally served from the verified local artifact. This
// establishes the same no-operational-call boundary used by serviceability.
app.MapGet("/v1/catalog/products", async (CancellationToken cancellationToken) =>
{
    string path = Path.Combine(artifactDirectory, "catalog.json");
    if (!File.Exists(path)) return Results.NotFound();
    await using FileStream stream = File.OpenRead(path);
    using JsonDocument snapshot = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    if (!snapshot.RootElement.TryGetProperty("products", out JsonElement products))
        return Results.Problem(statusCode: 503, title: "Module artifact is invalid.");
    List<CatalogProduct>? published = JsonSerializer.Deserialize<List<CatalogProduct>>(products.GetRawText(), new JsonSerializerOptions(JsonSerializerDefaults.Web));
    if (published is null) return Results.Problem(statusCode: 503, title: "Module artifact is invalid.");
    List<CatalogProduct> local = await ReadLocalCatalogProductsAsync(moduleStateDirectory, cancellationToken);
    return Results.Ok(published.Concat(local).OrderBy(product => product.Name, StringComparer.Ordinal).ToArray());
});
app.MapGet("/v1/catalog/lookups", async (CancellationToken cancellationToken) =>
{
    string path = Path.Combine(artifactDirectory, "catalog.json");
    if (!File.Exists(path)) return Results.NotFound();
    await using FileStream stream = File.OpenRead(path);
    using JsonDocument snapshot = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    return snapshot.RootElement.TryGetProperty("lookups", out JsonElement lookups)
        ? Results.Ok(lookups.Clone())
        : Results.Problem(statusCode: 503, title: "Module artifact is invalid.");
});
app.MapPost("/v1/catalog/products", async (CatalogProductCreate request, CancellationToken cancellationToken) =>
{
    if (moduleId != "catalog") return Results.NotFound();
    string sku = request.Sku?.Trim() ?? ""; string name = request.Name?.Trim() ?? "";
    if (sku.Length is < 1 or > 80 || name.Length is < 1 or > 240)
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["product"] = ["SKU and name are required within the supported lengths."] });
    List<CatalogProduct> local = await ReadLocalCatalogProductsAsync(moduleStateDirectory, cancellationToken);
    if (local.Any(product => string.Equals(product.Sku, sku, StringComparison.OrdinalIgnoreCase)))
        return Results.Conflict(new { code = "catalog.local_sku_exists" });
    CatalogProduct product = new(Guid.NewGuid().ToString("N"), sku, name, request.Description?.Trim(), 1,
        request.IsPerishable, request.IsQuickExpire, Math.Max(0, request.MinStockAlert), 1);
    local.Add(product); await WriteLocalCatalogProductsAsync(moduleStateDirectory, local, cancellationToken);
    return Results.Created($"/v1/catalog/products/{product.Id}", product);
});

// Financial reference data is a verified, immutable local snapshot. It is
// intentionally not proxied to ICSCO at request time.
app.MapGet("/v1/financial-reference/banks", async (CancellationToken cancellationToken) =>
{
    if (moduleId != "financial-reference") return Results.NotFound();
    string path = Path.Combine(artifactDirectory, "financial-reference.json");
    if (!File.Exists(path)) return Results.NotFound();
    await using FileStream stream = File.OpenRead(path);
    using JsonDocument snapshot = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    return snapshot.RootElement.TryGetProperty("banks", out JsonElement banks)
        ? Results.Ok(banks.Clone())
        : Results.Problem(statusCode: 503, title: "Module artifact is invalid.");
});
app.MapPost("/v1/financial-reference/card-prefixes/check", async (CardPrefixCheckRequest request, CancellationToken cancellationToken) =>
{
    if (moduleId != "financial-reference") return Results.NotFound();
    string digits = request.CardNumber?.Trim() ?? "";
    if (digits.Length < 6 || digits.Any(character => !char.IsAsciiDigit(character)))
        return Results.BadRequest(new { isValid = false, message = "Invalid request. Card number must be at least 6 digits." });
    string path = Path.Combine(artifactDirectory, "financial-reference.json");
    if (!File.Exists(path)) return Results.Problem(statusCode: 503, title: "Module artifact is unavailable.");
    await using FileStream stream = File.OpenRead(path);
    FinancialReferenceSnapshot? snapshot = await JsonSerializer.DeserializeAsync<FinancialReferenceSnapshot>(stream,
        new JsonSerializerOptions(JsonSerializerDefaults.Web), cancellationToken);
    FinancialReferenceCardPrefix? match = snapshot?.CardPrefixes
        .Where(prefix => prefix.IsActive && digits.StartsWith(prefix.Prefix, StringComparison.Ordinal))
        .OrderByDescending(prefix => prefix.Prefix.Length).FirstOrDefault();
    return match is null
        ? Results.NotFound(new { isValid = false, message = "Card prefix was not recognized." })
        : Results.Ok(new { isValid = true, message = match.BankName });
});

app.MapPost("/v1/pricing/quotes", async (LocalPricingQuoteRequest request, CancellationToken cancellationToken) =>
{
    if (moduleId != "pricing") return Results.NotFound();
    if (request.Items is null || request.Items.Count == 0 || request.Items.Any(item => item.Quantity <= 0))
        return Results.BadRequest(new { code = "pricing.items_invalid" });
    string path = Path.Combine(artifactDirectory, "pricing.json");
    if (!File.Exists(path)) return Results.Problem(statusCode: 503, title: "Module artifact is unavailable.");
    await using FileStream stream = File.OpenRead(path);
    PricingSnapshot? snapshot = await JsonSerializer.DeserializeAsync<PricingSnapshot>(stream,
        new JsonSerializerOptions(JsonSerializerDefaults.Web), cancellationToken);
    if (snapshot is null) return Results.Problem(statusCode: 503, title: "Module artifact is invalid.");
    var prices = snapshot.Prices.Where(price => price.IsActive).ToDictionary(price => price.ProductId, StringComparer.Ordinal);
    var lines = new List<object>(); decimal subtotal = 0;
    foreach (LocalPricingQuoteItem item in request.Items)
    {
        if (!prices.TryGetValue(item.ProductId, out LocalPrice? price))
            return Results.NotFound(new { code = "pricing.price_not_found", productId = item.ProductId });
        decimal total = price.Amount * item.Quantity; subtotal += total;
        lines.Add(new { productId = item.ProductId, quantity = item.Quantity, unitPrice = price.Amount, lineTotal = total });
    }
    return Results.Ok(new { currency = snapshot.Currency, subtotal, discount = 0m, total = subtotal, lines, evaluatedAt = DateTimeOffset.UtcNow });
});

await app.RunAsync();

static async Task<List<CatalogProduct>> ReadLocalCatalogProductsAsync(string stateDirectory, CancellationToken cancellationToken)
{
    string path = Path.Combine(stateDirectory, "catalog-products.json");
    if (!File.Exists(path)) return [];
    await using FileStream stream = File.OpenRead(path);
    return await JsonSerializer.DeserializeAsync<List<CatalogProduct>>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web), cancellationToken) ?? [];
}

static async Task WriteLocalCatalogProductsAsync(string stateDirectory, List<CatalogProduct> products, CancellationToken cancellationToken)
{
    Directory.CreateDirectory(stateDirectory);
    string path = Path.Combine(stateDirectory, "catalog-products.json");
    string temporary = Path.Combine(stateDirectory, $".catalog-products-{Guid.NewGuid():N}.tmp");
    await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(products), cancellationToken);
    File.Move(temporary, path, true);
}

sealed record ServiceabilityRequest(decimal Latitude, decimal Longitude);
sealed record ServiceabilityRules(string? AreaName);
sealed record CatalogProduct(string Id, string Sku, string Name, string? Description, int Status, bool IsPerishable,
    bool IsQuickExpire, int MinStockAlert, long Version);
sealed record CatalogProductCreate(string? Sku, string? Name, string? Description, bool IsPerishable, bool IsQuickExpire, int MinStockAlert);
sealed record CardPrefixCheckRequest(string? CardNumber);
sealed record FinancialReferenceSnapshot(IReadOnlyList<FinancialReferenceCardPrefix> CardPrefixes);
sealed record FinancialReferenceCardPrefix(string Prefix, string BankName, string Brand, bool IsActive, long Version);
sealed record LocalPricingQuoteRequest(IReadOnlyList<LocalPricingQuoteItem> Items);
sealed record LocalPricingQuoteItem(string ProductId, decimal Quantity);
sealed record PricingSnapshot(string Currency, IReadOnlyList<LocalPrice> Prices);
sealed record LocalPrice(string ProductId, decimal Amount, bool IsActive);
