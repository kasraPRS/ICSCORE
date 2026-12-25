using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Data;
using UserApi.Services.Icsco;

namespace UserApi.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/module-gateway/v1")]
public sealed class ModuleGatewayController(IModuleGatewayAuthorizer authorizer, ApiDbContext db) : ControllerBase
{
    [HttpGet("catalog/summary")]
    public async Task<IActionResult> CatalogSummary(CancellationToken cancellationToken)
    {
        if (!long.TryParse(Request.Headers["X-ICSCORE-Module-Installation"], out long installationId))
            return Unauthorized();
        try
        {
            await authorizer.AuthenticateAndRequireAsync(installationId,
                Request.Headers["X-ICSCORE-Module-Credential"].ToString(),
                Request.Headers["X-ICSCORE-Module-Instance"].ToString(), "catalog.read", cancellationToken);
            int products = await db.Products.AsNoTracking().CountAsync(x => x.IsActive, cancellationToken);
            return Ok(new { products });
        }
        catch (UnauthorizedAccessException) { return Unauthorized(); }
    }
}
