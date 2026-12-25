using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Interfaces.ServiceAreas;
using UserApi.Core.Models.DTOs.ServiceAreas;
using UserApi.Data;

namespace UserApi.Controllers;

[ApiController]
[Route("api/service-areas")]
public class ServiceAreasController : ControllerBase
{
    private readonly IServiceAreaLookupService _lookup;
    private readonly ApiDbContext _db;
    private readonly IHttpClientFactory _clients;

    public ServiceAreasController(IServiceAreaLookupService lookup, ApiDbContext db, IHttpClientFactory clients)
    {
        _lookup = lookup;
        _db = db;
        _clients = clients;
    }

    [HttpPost("lookup")]
    public async Task<IActionResult> Lookup([FromBody] ServiceAreaLookupRequestDto request, CancellationToken ct)
    {
        if (request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180)
            return BadRequest(new { code = "invalid_coordinates" });

        string? instance = await _db.VerifiedModuleInstallationAuthorizations.AsNoTracking()
            .Where(x => x.ModuleId == "serviceability" && !x.Revoked && x.ExpiresAt > DateTimeOffset.UtcNow)
            .Join(_db.InstalledModules.AsNoTracking(), x => x.Id, x => x.ActiveInstallationAuthorizationId,
                (authorization, module) => authorization.RuntimeInstanceId)
            .SingleOrDefaultAsync(ct);

        if (!string.IsNullOrWhiteSpace(instance) && instance.StartsWith("icscore-module-", StringComparison.Ordinal) &&
            instance["icscore-module-".Length..].All(char.IsAsciiDigit))
        {
            using HttpClient client = _clients.CreateClient("installed-module-runtime");
            using HttpResponseMessage response = await client.PostAsJsonAsync($"http://{instance}:8080/v1/serviceability/check",
                new { latitude = request.Latitude, longitude = request.Longitude }, ct);
            if (!response.IsSuccessStatusCode)
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "serviceability_module_unhealthy" });
            ServiceabilityModuleResponse? value = await response.Content.ReadFromJsonAsync<ServiceabilityModuleResponse>(cancellationToken: ct);
            if (value is null) return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "serviceability_module_invalid_response" });
            return Ok(new ServiceAreaLookupResponseDto
            {
                IsServiceable = value.IsServiceable,
                ServiceAreaName = value.AreaName,
                IsCurrentlyActive = value.IsServiceable,
                MeetsMinimumOrder = value.IsServiceable,
                FailureCode = value.IsServiceable ? null : value.ReasonCode,
                Message = value.IsServiceable ? "Evaluated by the verified local ICSCO serviceability module." : value.ReasonCode,
                EvaluatedAt = value.EvaluatedAt.UtcDateTime,
                ResolutionReason = "ICSCO_LOCAL_MODULE",
            });
        }

        // During migration the legacy lookup remains available only while no verified
        // local module has ever been installed. Once an installation exists but is not
        // runnable, fail closed instead of silently returning to the old data source.
        if (await _db.InstalledModules.AnyAsync(x => x.ModuleKey == "serviceability", ct))
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "serviceability_module_unavailable" });
        return Ok(await _lookup.LookupAsync(request, ct));
    }

    private sealed record ServiceabilityModuleResponse(bool IsServiceable, string? AreaName, string ReasonCode,
        DateTimeOffset EvaluatedAt);
}
