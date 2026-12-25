using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net.Http.Json;
using UserApi.Data;

namespace UserApi.Controllers;

// Read-only public catalog projection from the verified local ICSCO artifact.
// The endpoint intentionally has no provider fallback: if the local module is
// unavailable ICSCORE reports that fact instead of calling ICSCO operationally.
[ApiController]
[Route("api/installed-services/catalog")]
public sealed class InstalledCatalogController(ApiDbContext db, IHttpClientFactory clients) : ControllerBase
{
    [HttpGet("products")]
    [AllowAnonymous]
    public Task<IActionResult> Products(CancellationToken cancellationToken) => ProxyAsync("products", cancellationToken);

    [HttpGet("lookups")]
    [AllowAnonymous]
    public Task<IActionResult> Lookups(CancellationToken cancellationToken) => ProxyAsync("lookups", cancellationToken);

    [HttpPost("products")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> Create([FromBody] CatalogProductCreateRequest request, CancellationToken cancellationToken)
    {
        string? instance = await ActiveInstanceAsync(cancellationToken);
        if (instance is null)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "catalog_module_unavailable" });
        using HttpClient client = clients.CreateClient("installed-module-runtime");
        using HttpResponseMessage response = await client.PostAsJsonAsync($"http://{instance}:8080/v1/catalog/products", request, cancellationToken);
        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        return response.IsSuccessStatusCode ? new ContentResult { Content = body, ContentType = "application/json", StatusCode = StatusCodes.Status201Created }
            : StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "catalog_module_unhealthy" });
    }

    private async Task<IActionResult> ProxyAsync(string resource, CancellationToken cancellationToken)
    {
        string? instance = await ActiveInstanceAsync(cancellationToken);
        if (instance is null)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "catalog_module_unavailable" });

        using HttpClient client = clients.CreateClient("installed-module-runtime");
        using HttpResponseMessage response = await client.GetAsync($"http://{instance}:8080/v1/catalog/{resource}", cancellationToken);
        if (!response.IsSuccessStatusCode)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "catalog_module_unhealthy" });
        return Content(await response.Content.ReadAsStringAsync(cancellationToken), "application/json");
    }

    private async Task<string?> ActiveInstanceAsync(CancellationToken cancellationToken)
    {
        string? instance = await db.VerifiedModuleInstallationAuthorizations.AsNoTracking()
            .Where(x => x.ModuleId == "catalog" && !x.Revoked && x.ExpiresAt > DateTimeOffset.UtcNow)
            .Join(db.InstalledModules.AsNoTracking(), x => x.Id, x => x.ActiveInstallationAuthorizationId,
                (authorization, module) => authorization.RuntimeInstanceId)
            .SingleOrDefaultAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(instance) || !instance.StartsWith("icscore-module-", StringComparison.Ordinal) ||
            !instance["icscore-module-".Length..].All(char.IsAsciiDigit)
            ? null : instance;
    }
}

public sealed record CatalogProductCreateRequest(string? Sku, string? Name, string? Description,
    bool IsPerishable, bool IsQuickExpire, int MinStockAlert);
