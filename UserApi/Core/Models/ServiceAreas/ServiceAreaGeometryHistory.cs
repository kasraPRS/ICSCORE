namespace UserApi.Core.Models.ServiceAreas;

public class ServiceAreaGeometryHistory
{
    public long ServiceAreaGeometryHistoryId { get; set; }
    public int ServiceAreaId { get; set; }
    public int GeometryVersion { get; set; }
    public string GeoJson { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? CreatedByUserId { get; set; }
    public string? Reason { get; set; }
}
