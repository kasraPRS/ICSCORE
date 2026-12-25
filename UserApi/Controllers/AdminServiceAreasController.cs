using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces.ServiceAreas;
using UserApi.Core.Models.DTOs.ServiceAreas;

namespace UserApi.Controllers;

[ApiController]
[Route("api/admin/service-areas")]
[Authorize]
public class AdminServiceAreasController : ControllerBase
{
    private readonly IServiceAreaService _serviceAreas;
    private readonly IServiceAreaH3RebuildService _h3;
    private readonly IServiceAreaLookupService _lookup;

    public AdminServiceAreasController(
        IServiceAreaService serviceAreas,
        IServiceAreaH3RebuildService h3,
        IServiceAreaLookupService lookup)
    {
        _serviceAreas = serviceAreas;
        _h3 = h3;
        _lookup = lookup;
    }

    [HttpGet]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> List([FromQuery] bool includeInactive = true, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        return Ok(await _serviceAreas.ListAsync(includeInactive, page, pageSize, ct));
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        return Ok(await _serviceAreas.GetAsync(id, includeGeometry: true, ct));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create([FromBody] CreateServiceAreaRequestDto request, CancellationToken ct)
    {
        var item = await _serviceAreas.CreateAsync(request, GetUserId(), GetUserEmail(), GetIp(), HttpContext.TraceIdentifier, ct);
        return Ok(item);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateServiceAreaRequestDto request, CancellationToken ct)
    {
        return Ok(await _serviceAreas.UpdateAsync(id, request, GetUserId(), GetUserEmail(), GetIp(), HttpContext.TraceIdentifier, ct));
    }

    [HttpPut("{id:int}/geometry")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateGeometry(int id, [FromBody] UpdateServiceAreaGeometryRequestDto request, CancellationToken ct)
    {
        return Ok(await _serviceAreas.UpdateGeometryAsync(id, request, GetUserId(), GetUserEmail(), GetIp(), HttpContext.TraceIdentifier, ct));
    }

    [HttpPost("{id:int}/activate")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Activate(int id, CancellationToken ct)
    {
        await _serviceAreas.SetActiveAsync(id, true, GetUserId(), GetUserEmail(), GetIp(), HttpContext.TraceIdentifier, ct);
        return Ok();
    }

    [HttpPost("{id:int}/deactivate")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Deactivate(int id, CancellationToken ct)
    {
        await _serviceAreas.SetActiveAsync(id, false, GetUserId(), GetUserEmail(), GetIp(), HttpContext.TraceIdentifier, ct);
        return Ok();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await _serviceAreas.DeleteAsync(id, GetUserId(), GetUserEmail(), GetIp(), HttpContext.TraceIdentifier, ct);
        return Ok();
    }

    [HttpGet("{id:int}/geojson")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> GeoJson(int id, CancellationToken ct)
    {
        return Content(await _serviceAreas.GetGeoJsonAsync(id, ct), "application/geo+json");
    }

    [HttpGet("{id:int}/h3-geojson")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> H3GeoJson(int id, CancellationToken ct)
    {
        try
        {
            return Content(await _serviceAreas.GetH3GeoJsonAsync(id, ct), "application/geo+json");
        }
        catch (BusinessException ex) when (ex.Code == ServiceAreaErrors.NotFound.Code)
        {
            return NotFound(new { Code = ex.Code, ex.Message });
        }
    }

    [HttpGet("{id:int}/history")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> History(
        int id,
        [FromQuery] bool includeGeometry = true,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        return Ok(await _serviceAreas.GetHistoryAsync(id, includeGeometry, page, pageSize, ct));
    }

    [HttpGet("{id:int}/geometry-history")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> GeometryHistory(
        int id,
        [FromQuery] bool includeGeometry = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        return Ok(await _serviceAreas.GetHistoryAsync(id, includeGeometry, page, pageSize, ct));
    }

    [HttpGet("{id:int}/audit")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> Audit(int id, [FromQuery] ServiceAreaAuditQueryDto query, CancellationToken ct)
    {
        return Ok(await _serviceAreas.GetAuditAsync(id, query, ct));
    }

    [HttpGet("{id:int}/overlaps")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> Overlaps(
        int id,
        [FromQuery] bool includeGeometry = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        return Ok(await _serviceAreas.GetOverlapsAsync(id, includeGeometry, page, pageSize, ct));
    }

    [HttpPost("validate-geometry")]
    [Authorize(Roles = "Admin,Operator")]
    public IActionResult ValidateGeometry([FromBody] ValidateServiceAreaGeometryRequestDto request)
    {
        return Ok(_serviceAreas.ValidateGeometry(request));
    }

    [HttpPost("test-location")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> TestLocation([FromBody] ServiceAreaLookupRequestDto request, CancellationToken ct)
    {
        return Ok(await _lookup.LookupAsync(request, ct));
    }

    [HttpPost("{id:int}/h3/rebuild")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> RebuildH3(int id, CancellationToken ct)
    {
        return Ok(await _h3.RebuildAsync(id, GetUserId(), GetUserEmail(), ct));
    }

    [HttpPost("h3/rebuild-all")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> RebuildAllH3(CancellationToken ct)
    {
        return Ok(new { count = await _h3.RebuildAllAsync(ct) });
    }

    [HttpGet("{id:int}/h3/status")]
    [Authorize(Roles = "Admin,Operator")]
    public async Task<IActionResult> H3Status(int id, CancellationToken ct)
    {
        return Ok(await _h3.GetStatusAsync(id, ct));
    }

    private string? GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier);
    private string? GetUserEmail() => User.FindFirstValue(ClaimTypes.Email);
    private string? GetIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
}
