namespace UserApi.Core.Models.ServiceAreas;

public class ServiceAreaExceptionDate
{
    public int ServiceAreaExceptionDateId { get; set; }
    public int ServiceAreaId { get; set; }
    public DateOnly Date { get; set; }
    public bool IsClosed { get; set; } = true;
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public string? Reason { get; set; }

    public ServiceArea ServiceArea { get; set; } = null!;
}
