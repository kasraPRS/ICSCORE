using UserApi.Core.Errors;
using UserApi.Core.Exceptions;

namespace UserApi.Core.Domain.Fleet;

public sealed class Driver
{
    public const int MaxNameLength = 120;
    public const int MaxLicenseNumberLength = 64;

    public int DriverId { get; private set; }
    public string FullName { get; private set; } = null!;
    public string LicenseNumber { get; private set; } = null!;
    public ICollection<DriverVehicle> VehicleAssignments { get; } = new List<DriverVehicle>();
    public ICollection<DriverServiceArea> ServiceAreaAssignments { get; } = new List<DriverServiceArea>();

    public Driver(string fullName, string licenseNumber) => Update(fullName, licenseNumber);

    private Driver() { }

    public void Update(string fullName, string licenseNumber)
    {
        var name = fullName?.Trim();
        var license = licenseNumber?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength || name.Contains('\0') ||
            string.IsNullOrEmpty(license) || license.Length > MaxLicenseNumberLength || license.Contains('\0'))
        {
            throw new BusinessException(FleetErrors.InvalidDriver);
        }

        FullName = name;
        LicenseNumber = license;
    }
}
