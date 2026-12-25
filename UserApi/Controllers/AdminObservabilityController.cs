using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserApi.Services.Observability;

namespace UserApi.Controllers;

[ApiController]
[Route("api/admin/observability")]
[Authorize(Roles = "Admin,Operator")]
public sealed class AdminObservabilityController(
    OperationalTelemetry telemetry,
    RedisTelemetry? redisTelemetry = null) : ControllerBase
{
    [HttpGet("metrics")]
    [ProducesResponseType<OperationalMetricsSnapshot>(StatusCodes.Status200OK)]
    public ActionResult<OperationalMetricsSnapshot> Metrics() =>
        Ok(telemetry.Snapshot());

    [HttpGet("redis")]
    [ProducesResponseType<RedisMetricsSnapshot>(StatusCodes.Status200OK)]
    public ActionResult<RedisMetricsSnapshot> RedisMetrics() =>
        Ok(redisTelemetry?.Snapshot() ?? new RedisMetricsSnapshot(0, 0, 0, 0, 0, 0, 0, 0, false, DateTime.UtcNow));
}
