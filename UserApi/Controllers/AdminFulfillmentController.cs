using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserApi.Core.DTOs.Fulfillment;
using UserApi.Core.Services.Fulfillment;

namespace UserApi.Controllers;

[ApiController]
[Route("api/admin/fulfillment")]
[Authorize(Roles = "Admin,Operator")]
public class AdminFulfillmentController : ControllerBase
{
    private readonly IFulfillmentIntegrationService _fulfillment;

    public AdminFulfillmentController(IFulfillmentIntegrationService fulfillment)
    {
        _fulfillment = fulfillment;
    }

    [HttpPost("products/{productId:int}/sync")]
    public async Task<IActionResult> SyncProduct(int productId, CancellationToken ct)
    {
        var result = await _fulfillment.SyncProductAsync(productId, ct);
        return Ok(result);
    }
}
