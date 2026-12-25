using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.Interfaces.ServiceAreas;
using UserApi.Core.Models.DTOs.ServiceAreas;
using UserApi.Services.Cache;

namespace UserApi.Services.ServiceAreas;

public sealed class CachedServiceAreaLookupService(
    ServiceAreaLookupService source,
    ICacheService cache,
    CacheInvalidationService invalidation,
    IRedisKeyFactory keys,
    IOptions<CacheOptions> cacheOptions) : IServiceAreaLookupService
{
    public async Task<ServiceAreaLookupResponseDto> LookupAsync(
        ServiceAreaLookupRequestDto request,
        CancellationToken ct = default)
    {
        if (request.EvaluationTime.HasValue)
            return await source.LookupAsync(request, ct);

        var version = await invalidation.GetVersionAsync(CacheKeys.ServiceAreaLookupVersion, ct);
        var requestHash = keys.HashScope(
            decimal.Round(request.Latitude, 5),
            decimal.Round(request.Longitude, 5),
            request.BasketAmount?.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) ?? "none");
        var key = CacheKeys.ServiceAreaLookup(version, requestHash);
        var ttl = TimeSpan.FromSeconds(Math.Clamp(cacheOptions.Value.ServiceAreaLookupTtlSeconds, 5, 300));

        return await cache.GetOrSetAsync<ServiceAreaLookupResponseDto>(
            key,
            async token => await source.LookupAsync(request, token),
            ttl,
            ct) ?? await source.LookupAsync(request, ct);
    }

    // Checkout and other final delivery decisions always validate against PostgreSQL/PostGIS.
    public Task<ServiceAreaLookupResponseDto> EnsureServiceableAsync(
        decimal? latitude,
        decimal? longitude,
        decimal orderAmount,
        DateTime? evaluationTime = null,
        CancellationToken ct = default) =>
        source.EnsureServiceableAsync(latitude, longitude, orderAmount, evaluationTime, ct);
}
