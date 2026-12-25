using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net.Http.Json;
using UserApi.Core.Models.DTOs;
using UserApi.Data;

namespace UserApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CardController(ApiDbContext db, IHttpClientFactory clients) : ControllerBase
    {
        // This is a compatibility endpoint. Its decision comes only from the
        // verified local financial-reference module; it never reads legacy prefixes.
        [HttpPost("CheckPrefix")]
        public async Task<IActionResult> CheckCardPrefix(
            [FromBody] CheckCardPrefixRequest request,
            CancellationToken ct)
        {
            if (request == null || string.IsNullOrEmpty(request.CardNumber) || request.CardNumber.Length < 6)
            {
                return BadRequest(new CheckCardPrefixResponseDto
                {
                    IsValid = false,
                    Message = "Invalid request. Card number must be at least 6 digits."
                });
            }

            string? instance = await db.VerifiedModuleInstallationAuthorizations.AsNoTracking()
                .Where(x => x.ModuleId == "financial-reference" && !x.Revoked && x.ExpiresAt > DateTimeOffset.UtcNow)
                .Join(db.InstalledModules.AsNoTracking(), x => x.Id, x => x.ActiveInstallationAuthorizationId,
                    (authorization, module) => authorization.RuntimeInstanceId)
                .SingleOrDefaultAsync(ct);
            if (string.IsNullOrWhiteSpace(instance) || !instance.StartsWith("icscore-module-", StringComparison.Ordinal) ||
                !instance["icscore-module-".Length..].All(char.IsAsciiDigit))
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "financial_reference_module_unavailable" });

            using HttpClient client = clients.CreateClient("installed-module-runtime");
            using HttpResponseMessage response = await client.PostAsJsonAsync(
                $"http://{instance}:8080/v1/financial-reference/card-prefixes/check", request, ct);
            FinancialCardPrefixResponse? result = await response.Content.ReadFromJsonAsync<FinancialCardPrefixResponse>(cancellationToken: ct);
            if (result is null)
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "financial_reference_module_unhealthy" });
            CheckCardPrefixResponseDto payload = new() { IsValid = result.IsValid, Message = result.Message };
            return response.IsSuccessStatusCode ? Ok(payload) : NotFound(payload);
        }
    }

    public sealed record FinancialCardPrefixResponse(bool IsValid, string Message);
}
