namespace UserApi.Core.Models.ServiceAreas;

public class ServiceAreaH3Cell
{
    public long ServiceAreaH3CellId { get; set; }
    public int ServiceAreaId { get; set; }
    public string H3Index { get; set; } = null!;
    public int Resolution { get; set; }
    public int GeometryVersion { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ServiceArea ServiceArea { get; set; } = null!;
}
