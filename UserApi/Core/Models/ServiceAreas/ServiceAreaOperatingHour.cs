namespace UserApi.Core.Models.ServiceAreas;

public class ServiceAreaOperatingHour
{
    public int ServiceAreaOperatingHourId { get; set; }
    public int ServiceAreaId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsClosed { get; set; }
    public int SortOrder { get; set; }

    public ServiceArea ServiceArea { get; set; } = null!;
}
