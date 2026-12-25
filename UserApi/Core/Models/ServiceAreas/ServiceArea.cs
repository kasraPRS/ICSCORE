using NetTopologySuite.Geometries;

namespace UserApi.Core.Models.ServiceAreas;

public class ServiceArea
{
    public int ServiceAreaId { get; set; }
    public string Name { get; set; } = null!;
    public string Code { get; set; } = null!;
    public string? Description { get; set; }
    public Geometry Geometry { get; set; } = null!;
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
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public string? CreatedByUserId { get; set; }
    public string? UpdatedByUserId { get; set; }
    public uint Version { get; set; }
    public int GeometryVersion { get; set; } = 1;
    public DateTime? H3IndexedAt { get; set; }
    public int? H3IndexedGeometryVersion { get; set; }
    public bool IsDeleted { get; set; }

    public ICollection<ServiceAreaOperatingHour> OperatingHours { get; set; } = new List<ServiceAreaOperatingHour>();
    public ICollection<ServiceAreaExceptionDate> ExceptionDates { get; set; } = new List<ServiceAreaExceptionDate>();
    public ICollection<ServiceAreaH3Cell> H3Cells { get; set; } = new List<ServiceAreaH3Cell>();
}
