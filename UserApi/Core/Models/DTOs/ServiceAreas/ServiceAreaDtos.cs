namespace UserApi.Core.Models.DTOs.ServiceAreas;

public class ServiceAreaOperatingHourDto
{
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsClosed { get; set; }
    public int SortOrder { get; set; }
}

public class CreateServiceAreaRequestDto
{
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public string? Description { get; set; }
    public string GeoJson { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public int Priority { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal MinimumOrderAmount { get; set; }
    public string Currency { get; set; } = "IRR";
    public string DisplayColor { get; set; } = "#2F80ED";
    public string? BorderColor { get; set; }
    public string TimeZoneId { get; set; } = "Asia/Tehran";
    public DateTime? EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public List<ServiceAreaOperatingHourDto> OperatingHours { get; set; } = new();
}

public class UpdateServiceAreaRequestDto
{
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public int Priority { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal MinimumOrderAmount { get; set; }
    public string Currency { get; set; } = "IRR";
    public string DisplayColor { get; set; } = "#2F80ED";
    public string? BorderColor { get; set; }
    public string TimeZoneId { get; set; } = "Asia/Tehran";
    public DateTime? EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public uint Version { get; set; }
    public List<ServiceAreaOperatingHourDto> OperatingHours { get; set; } = new();
}

public class UpdateServiceAreaGeometryRequestDto
{
    public string GeoJson { get; set; } = "";
    public uint Version { get; set; }
    public string? Reason { get; set; }
}

public class ServiceAreaListItemDto
{
    public int ServiceAreaId { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public bool IsActive { get; set; }
    public int Priority { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal MinimumOrderAmount { get; set; }
    public string DisplayColor { get; set; } = "";
    public int GeometryVersion { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class ServiceAreaDetailDto : ServiceAreaListItemDto
{
    public string? Description { get; set; }
    public string Currency { get; set; } = "IRR";
    public string? BorderColor { get; set; }
    public string TimeZoneId { get; set; } = "Asia/Tehran";
    public DateTime? EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public uint Version { get; set; }
    public string? GeoJson { get; set; }
    public List<ServiceAreaOperatingHourDto> OperatingHours { get; set; } = new();
}

public class ServiceAreaLookupRequestDto
{
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public DateTime? EvaluationTime { get; set; }
    public decimal? BasketAmount { get; set; }
}

public class ServiceAreaLookupResponseDto
{
    public bool IsServiceable { get; set; }
    public int? ServiceAreaId { get; set; }
    public string? ServiceAreaName { get; set; }
    public int? SelectedPriority { get; set; }
    public decimal? DeliveryFee { get; set; }
    public decimal? MinimumOrderAmount { get; set; }
    public bool MeetsMinimumOrder { get; set; }
    public bool IsCurrentlyActive { get; set; }
    public string? FailureCode { get; set; }
    public string Message { get; set; } = "";
    public DateTime EvaluatedAt { get; set; }
    public int? GeometryVersion { get; set; }
    public int CandidateCount { get; set; }
    public string? H3Index { get; set; }
    public int H3CandidateCount { get; set; }
    public string ResolutionReason { get; set; } = "";
    public List<string> AppliedTieBreakers { get; set; } = new();
    public List<ServiceAreaLookupCandidateDto> Candidates { get; set; } = new();
}

public class ServiceAreaLookupCandidateDto
{
    public int ServiceAreaId { get; set; }
    public string Name { get; set; } = "";
    public int Priority { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal MinimumOrderAmount { get; set; }
    public int GeometryVersion { get; set; }
    public bool IsWithinOperatingHours { get; set; }
}

public class ServiceAreaH3StatusDto
{
    public int ServiceAreaId { get; set; }
    public int GeometryVersion { get; set; }
    public int? IndexedGeometryVersion { get; set; }
    public DateTime? IndexedAt { get; set; }
    public int CellCount { get; set; }
    public int? PreviousCellCount { get; set; }
    public int? NewCellCount { get; set; }
    public bool IsReady => IndexedGeometryVersion == GeometryVersion && CellCount > 0;
}

public class ValidateServiceAreaGeometryRequestDto
{
    public string GeoJson { get; set; } = "";
}

public class ValidateServiceAreaGeometryResponseDto
{
    public bool IsValid { get; set; }
    public string? ErrorCode { get; set; }
    public string? GeometryReason { get; set; }
    public string? GeometryType { get; set; }
    public int Srid { get; set; }
    public int VertexCount { get; set; }
    public double Area { get; set; }
}

public class ServiceAreaAuditQueryDto
{
    public string? Action { get; set; }
    public string? Actor { get; set; }
    public DateTime? FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}

public class ServiceAreaAuditLogDto
{
    public long ServiceAreaAuditLogId { get; set; }
    public int? ServiceAreaId { get; set; }
    public string Action { get; set; } = "";
    public string? UserId { get; set; }
    public string? UserEmail { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? IpAddress { get; set; }
    public string? CorrelationId { get; set; }
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
    public int? PreviousGeometryVersion { get; set; }
    public int? NewGeometryVersion { get; set; }
    public string Status { get; set; } = "";
    public string? Message { get; set; }
}

public class ServiceAreaOverlapDto
{
    public int BaseServiceAreaId { get; set; }
    public int OverlappingServiceAreaId { get; set; }
    public string OverlappingServiceAreaName { get; set; } = "";
    public int BasePriority { get; set; }
    public int OverlappingPriority { get; set; }
    public bool BaseIsActive { get; set; }
    public bool OverlappingIsActive { get; set; }
    public double IntersectionArea { get; set; }
    public double OverlapPercentageOfBase { get; set; }
    public double OverlapPercentageOfOther { get; set; }
    public int WinningServiceAreaId { get; set; }
    public string ResolutionReason { get; set; } = "";
    public string? IntersectionGeoJson { get; set; }
}
