using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Models.DTOs.ServiceAreas;
using UserApi.Data;

namespace UserApi.Controllers;

// Consumer-facing dispatch to the verified local module only.  ICSCO is never an
// operational fallback: if no trusted local runtime is active, this fails closed.
[ApiController]
[AllowAnonymous]
[Route("api/installed-services/serviceability")]
public sealed class InstalledServiceabilityController(ApiDbContext db, IHttpClientFactory clients) : ControllerBase
{
    [HttpGet("check")]
    public Task<IActionResult> CheckGet([FromQuery] decimal latitude, [FromQuery] decimal longitude, CancellationToken cancellationToken) =>
        Check(new ServiceAreaLookupRequestDto { Latitude = latitude, Longitude = longitude }, cancellationToken);

    [HttpPost("check")]
    public async Task<IActionResult> Check([FromBody] ServiceAreaLookupRequestDto request, CancellationToken cancellationToken)
    {
        if (request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180)
            return BadRequest(new { code = "invalid_coordinates" });
        string? instance = await db.VerifiedModuleInstallationAuthorizations.AsNoTracking()
            .Where(x => x.ModuleId == "serviceability" && !x.Revoked && x.ExpiresAt > DateTimeOffset.UtcNow)
            .Join(db.InstalledModules.AsNoTracking(), x => x.Id, x => x.ActiveInstallationAuthorizationId,
                (authorization, module) => authorization.RuntimeInstanceId)
            .SingleOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(instance) || !instance.StartsWith("icscore-module-", StringComparison.Ordinal) ||
            !instance["icscore-module-".Length..].All(char.IsAsciiDigit))
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "serviceability_module_unavailable" });
        using HttpClient client = clients.CreateClient("installed-module-runtime");
        using HttpResponseMessage response = await client.PostAsJsonAsync($"http://{instance}:8080/v1/serviceability/check",
            new { latitude = request.Latitude, longitude = request.Longitude }, cancellationToken);
        if (!response.IsSuccessStatusCode)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "serviceability_module_unhealthy" });
        return Content(await response.Content.ReadAsStringAsync(cancellationToken), "application/json");
    }
}
