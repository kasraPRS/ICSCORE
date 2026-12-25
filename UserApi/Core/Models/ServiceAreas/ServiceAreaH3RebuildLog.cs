namespace UserApi.Core.Models.ServiceAreas;

public class ServiceAreaH3RebuildLog
{
    public long ServiceAreaH3RebuildLogId { get; set; }
    public int ServiceAreaId { get; set; }
    public int GeometryVersion { get; set; }
    public int Resolution { get; set; }
    public string Status { get; set; } = "Running";
    public int AttemptCount { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public string? ErrorMessage { get; set; }
    public int CellCount { get; set; }
}
