using UserApi.Core.Models.DTOs.ServiceAreas;

namespace UserApi.Core.Interfaces.ServiceAreas;

public interface IServiceAreaService
{
    Task<IReadOnlyList<ServiceAreaListItemDto>> ListAsync(bool includeInactive, int page, int pageSize, CancellationToken ct = default);
    Task<ServiceAreaDetailDto> GetAsync(int id, bool includeGeometry, CancellationToken ct = default);
    Task<ServiceAreaDetailDto> CreateAsync(CreateServiceAreaRequestDto request, string? userId, string? userEmail, string? ip, string? correlationId, CancellationToken ct = default);
    Task<ServiceAreaDetailDto> UpdateAsync(int id, UpdateServiceAreaRequestDto request, string? userId, string? userEmail, string? ip, string? correlationId, CancellationToken ct = default);
    Task<ServiceAreaDetailDto> UpdateGeometryAsync(int id, UpdateServiceAreaGeometryRequestDto request, string? userId, string? userEmail, string? ip, string? correlationId, CancellationToken ct = default);
    Task SetActiveAsync(int id, bool isActive, string? userId, string? userEmail, string? ip, string? correlationId, CancellationToken ct = default);
    Task DeleteAsync(int id, string? userId, string? userEmail, string? ip, string? correlationId, CancellationToken ct = default);
    Task<string> GetGeoJsonAsync(int id, CancellationToken ct = default);
    Task<string> GetH3GeoJsonAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<ServiceAreaGeometryHistoryDto>> GetHistoryAsync(int id, bool includeGeometry = false, int page = 1, int pageSize = 50, CancellationToken ct = default);
    Task<IReadOnlyList<ServiceAreaAuditLogDto>> GetAuditAsync(int id, ServiceAreaAuditQueryDto query, CancellationToken ct = default);
    Task<IReadOnlyList<ServiceAreaOverlapDto>> GetOverlapsAsync(int id, bool includeGeometry = false, int page = 1, int pageSize = 50, CancellationToken ct = default);
    ValidateServiceAreaGeometryResponseDto ValidateGeometry(ValidateServiceAreaGeometryRequestDto request);
}

public class ServiceAreaGeometryHistoryDto
{
    public long ServiceAreaGeometryHistoryId { get; set; }
    public int GeometryVersion { get; set; }
    public string? GeoJson { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedByUserId { get; set; }
    public string? Reason { get; set; }
}
