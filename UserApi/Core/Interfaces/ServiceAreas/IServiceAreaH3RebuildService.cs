using UserApi.Core.Models.DTOs.ServiceAreas;

namespace UserApi.Core.Interfaces.ServiceAreas;

public interface IServiceAreaH3RebuildService
{
    Task<ServiceAreaH3StatusDto> RebuildAsync(int serviceAreaId, string? userId = null, string? userEmail = null, CancellationToken ct = default);
    Task<int> RebuildAllAsync(CancellationToken ct = default);
    Task<ServiceAreaH3StatusDto> GetStatusAsync(int serviceAreaId, CancellationToken ct = default);
}
