using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Models.DTOs;
using UserApi.Data;
using UserApi.Services.Cache;

namespace UserApi.Controllers;

[ApiController]
[AllowAnonymous]
public sealed class HealthController(ApiDbContext db, IRedisConnectionProvider? redis = null) : ControllerBase
{
    [HttpGet("/health/live")]
    [ProducesResponseType<ServiceHealthResponseDto>(StatusCodes.Status200OK)]
    public ActionResult<ServiceHealthResponseDto> Live() =>
        Ok(new ServiceHealthResponseDto("Healthy", DateTime.UtcNow, []));

    [HttpGet("/health/ready")]
    [ProducesResponseType<ServiceHealthResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ServiceHealthResponseDto>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ServiceHealthResponseDto>> Ready(CancellationToken ct)
    {
        var dependencies = new List<DependencyHealthDto>();
        try
        {
            if (!await db.Database.CanConnectAsync(ct))
            {
                dependencies.Add(new DependencyHealthDto("postgresql", "Unhealthy"));
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new ServiceHealthResponseDto("Unhealthy", DateTime.UtcNow, dependencies));
            }

            dependencies.Add(new DependencyHealthDto("postgresql", "Healthy"));
            var pendingMigrations = (await db.Database.GetPendingMigrationsAsync(ct)).ToArray();
            dependencies.Add(
                pendingMigrations.Length == 0
                    ? new DependencyHealthDto("migrations", "Healthy")
                    : new DependencyHealthDto(
                        "migrations",
                        "Unhealthy",
                        $"{pendingMigrations.Length} pending migration(s)."));
        }
        catch (Exception)
        {
            dependencies.Add(new DependencyHealthDto("postgresql", "Unhealthy"));
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new ServiceHealthResponseDto("Unhealthy", DateTime.UtcNow, dependencies));
        }

        if (redis is not null)
        {
            var redisHealth = await redis.CheckHealthAsync(ct);
            dependencies.Add(new DependencyHealthDto(
                "redis-cache",
                redisHealth.Status,
                redisHealth.Enabled
                    ? redisHealth.Available
                        ? "Shared cache and coordination are available."
                        : redisHealth.FallbackEnabled
                            ? "Redis is unavailable; PostgreSQL fallback is active and cross-instance realtime is degraded."
                            : "Redis is unavailable and fallback is disabled."
                    : "Redis is disabled; PostgreSQL remains the source of record."));

            var coordinationHealth = await redis.CheckCoordinationHealthAsync(ct);
            dependencies.Add(new DependencyHealthDto(
                "redis-coordination",
                coordinationHealth.Status,
                coordinationHealth.Enabled
                    ? coordinationHealth.Available
                        ? redis.UsesDedicatedCoordinationConnection
                            ? "Dedicated coordination Redis is available."
                            : "Coordination shares the cache Redis endpoint."
                        : coordinationHealth.FallbackEnabled
                            ? "Coordination Redis is unavailable; configured fallback is active."
                            : "Coordination Redis is unavailable; security-sensitive operations fail closed."
                    : "Redis coordination is disabled."));
        }

        var unhealthy = dependencies.Any(dependency => dependency.Status == "Unhealthy");
        var degraded = dependencies.Any(dependency => dependency.Status is "Degraded" or "Disabled");
        var response = new ServiceHealthResponseDto(
            unhealthy ? "Unhealthy" : degraded ? "Degraded" : "Healthy",
            DateTime.UtcNow,
            dependencies);
        return unhealthy
            ? StatusCode(StatusCodes.Status503ServiceUnavailable, response)
            : Ok(response);
    }
}
