using UserApi.Core.Models.DTOs.ServiceAreas;

namespace UserApi.Core.Interfaces.ServiceAreas;

public interface IServiceAreaLookupService
{
    Task<ServiceAreaLookupResponseDto> LookupAsync(ServiceAreaLookupRequestDto request, CancellationToken ct = default);
    Task<ServiceAreaLookupResponseDto> EnsureServiceableAsync(decimal? latitude, decimal? longitude, decimal orderAmount, DateTime? evaluationTime = null, CancellationToken ct = default);
}
