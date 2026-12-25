namespace UserApi.Core.Domain.Fleet;

public sealed class DriverVehicle
{
    public int DriverId { get; private set; }
    public Driver Driver { get; private set; } = null!;
    public int VehicleId { get; private set; }
    public Vehicle Vehicle { get; private set; } = null!;
}
