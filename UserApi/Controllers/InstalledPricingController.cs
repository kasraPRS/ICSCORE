using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net.Http.Json;
using UserApi.Data;

namespace UserApi.Controllers;

[ApiController]
[Route("api/installed-services/pricing")]
public sealed class InstalledPricingController(ApiDbContext db, IHttpClientFactory clients) : ControllerBase
{
    [HttpPost("quotes")]
    [Authorize]
    public async Task<IActionResult> Quote([FromBody] InstalledPricingQuoteRequest request, CancellationToken cancellationToken)
    {
        string? instance = await db.VerifiedModuleInstallationAuthorizations.AsNoTracking()
            .Where(x => x.ModuleId == "pricing" && !x.Revoked && x.ExpiresAt > DateTimeOffset.UtcNow)
            .Join(db.InstalledModules.AsNoTracking(), x => x.Id, x => x.ActiveInstallationAuthorizationId,
                (authorization, module) => authorization.RuntimeInstanceId).SingleOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(instance) || !instance.StartsWith("icscore-module-", StringComparison.Ordinal) ||
            !instance["icscore-module-".Length..].All(char.IsAsciiDigit))
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "pricing_module_unavailable" });
        using HttpClient client = clients.CreateClient("installed-module-runtime");
        using HttpResponseMessage response = await client.PostAsJsonAsync($"http://{instance}:8080/v1/pricing/quotes", request, cancellationToken);
        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        return new ContentResult { Content = body, ContentType = "application/json", StatusCode = (int)response.StatusCode };
    }
}

public sealed record InstalledPricingQuoteRequest(IReadOnlyList<InstalledPricingQuoteItem> Items);
public sealed record InstalledPricingQuoteItem(string ProductId, decimal Quantity);
