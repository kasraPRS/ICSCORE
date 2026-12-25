using UserApi.Core.Models.ServiceAreas;

namespace UserApi.Core.Domain.Fleet;

public sealed class DriverServiceArea
{
    public int DriverId { get; private set; }
    public Driver Driver { get; private set; } = null!;
    public int ServiceAreaId { get; private set; }
    public ServiceArea ServiceArea { get; private set; } = null!;
}
