using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Data;

namespace UserApi.Controllers;

// Public read projection from the verified local financial-reference artifact.
// There is deliberately no ICSCO provider fallback in this request path.
[ApiController]
[Route("api/installed-services/financial-reference")]
public sealed class InstalledFinancialReferenceController(ApiDbContext db, IHttpClientFactory clients) : ControllerBase
{
    [HttpGet("banks")]
    [AllowAnonymous]
    public async Task<IActionResult> Banks(CancellationToken cancellationToken)
    {
        string? instance = await db.VerifiedModuleInstallationAuthorizations.AsNoTracking()
            .Where(x => x.ModuleId == "financial-reference" && !x.Revoked && x.ExpiresAt > DateTimeOffset.UtcNow)
            .Join(db.InstalledModules.AsNoTracking(), x => x.Id, x => x.ActiveInstallationAuthorizationId,
                (authorization, module) => authorization.RuntimeInstanceId)
            .SingleOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(instance) || !instance.StartsWith("icscore-module-", StringComparison.Ordinal) ||
            !instance["icscore-module-".Length..].All(char.IsAsciiDigit))
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "financial_reference_module_unavailable" });

        using HttpClient client = clients.CreateClient("installed-module-runtime");
        using HttpResponseMessage response = await client.GetAsync($"http://{instance}:8080/v1/financial-reference/banks", cancellationToken);
        if (!response.IsSuccessStatusCode)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "financial_reference_module_unhealthy" });
        return Content(await response.Content.ReadAsStringAsync(cancellationToken), "application/json");
    }
}
