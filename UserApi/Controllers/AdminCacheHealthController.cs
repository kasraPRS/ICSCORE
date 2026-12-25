using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UserApi.Services.Cache;

namespace UserApi.Controllers;

[ApiController]
[Route("api/admin/cache")]
[Authorize(Roles = "Admin")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class AdminCacheHealthController(
    IOptions<CacheOptions> options,
    IRedisConnectionProvider connections,
    IRedisStore store,
    IRedisKeyFactory keys,
    IWebHostEnvironment environment,
    ILogger<AdminCacheHealthController> logger) : ControllerBase
{
    [HttpGet("health")]
    public async Task<IActionResult> Health(CancellationToken ct)
    {
        var cache = options.Value;
        var stopwatch = Stopwatch.StartNew();
        var dependency = await connections.CheckHealthAsync(ct);
        var coordination = await connections.CheckCoordinationHealthAsync(ct);
        if (!dependency.Available)
        {
            var degradedButAvailable = dependency.FallbackEnabled &&
                                       (coordination.Available || coordination.FallbackEnabled);
            return StatusCode(
                degradedButAvailable ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable,
                new
                {
                    status = dependency.Status,
                    redisReachable = false,
                    enabled = dependency.Enabled,
                    fallbackEnabled = dependency.FallbackEnabled,
                    coordinationStatus = coordination.Status,
                    coordinationReachable = coordination.Available,
                    dedicatedCoordination = connections.UsesDedicatedCoordinationConnection,
                    cacheProvider = cache.Provider,
                    environment = environment.EnvironmentName,
                    responseTimeMs = stopwatch.Elapsed.TotalMilliseconds
                });
        }

        var key = keys.Create("operations", "health", "probe", Guid.NewGuid().ToString("N"));
        var payload = "icscore-cache-health"u8.ToArray();
        try
        {
            await store.SetAsync(key, payload, TimeSpan.FromSeconds(30), ct);
            var value = await store.GetAsync(key, ct);
            await store.RemoveAsync(key, ct);
            var healthy = value?.SequenceEqual(payload) == true &&
                          (coordination.Available || coordination.FallbackEnabled);
            return healthy
                ? Ok(new
                {
                    status = "Healthy",
                    redisReachable = true,
                    enabled = true,
                    fallbackEnabled = dependency.FallbackEnabled,
                    coordinationStatus = coordination.Status,
                    coordinationReachable = coordination.Available,
                    dedicatedCoordination = connections.UsesDedicatedCoordinationConnection,
                    cacheProvider = cache.Provider,
                    environment = environment.EnvironmentName,
                    responseTimeMs = stopwatch.Elapsed.TotalMilliseconds
                })
                : StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    status = "Unhealthy",
                    redisReachable = true,
                    coordinationStatus = coordination.Status,
                    coordinationReachable = coordination.Available
                });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis cache read/write/delete health probe failed");
            var degradedButAvailable = dependency.FallbackEnabled &&
                                       (coordination.Available || coordination.FallbackEnabled);
            return StatusCode(
                degradedButAvailable ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable,
                new
                {
                    status = degradedButAvailable ? "Degraded" : "Unhealthy",
                    redisReachable = false,
                    coordinationStatus = coordination.Status,
                    coordinationReachable = coordination.Available
                });
        }
    }
}
