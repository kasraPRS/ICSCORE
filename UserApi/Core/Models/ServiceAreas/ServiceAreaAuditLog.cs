namespace UserApi.Core.Models.ServiceAreas;

public class ServiceAreaAuditLog
{
    public long ServiceAreaAuditLogId { get; set; }
    public int? ServiceAreaId { get; set; }
    public string Action { get; set; } = null!;
    public string? UserId { get; set; }
    public string? UserEmail { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? IpAddress { get; set; }
    public string? CorrelationId { get; set; }
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
    public int? PreviousGeometryVersion { get; set; }
    public int? NewGeometryVersion { get; set; }
    public string Status { get; set; } = "Succeeded";
    public string? Message { get; set; }
}
