using UserApi.Core.Errors;
using UserApi.Core.Exceptions;

namespace UserApi.Core.Domain.Fleet;

public sealed class Vehicle
{
    public const int MaxRegistrationPlateLength = 32;
    public const int MaxModelLength = 120;

    public int VehicleId { get; private set; }
    public string RegistrationPlate { get; private set; } = null!;
    public string? Model { get; private set; }
    public ICollection<DriverVehicle> DriverAssignments { get; } = new List<DriverVehicle>();

    public Vehicle(string registrationPlate, string? model = null) => UpdateRegistration(registrationPlate, model);

    private Vehicle() { }

    public void UpdateRegistration(string registrationPlate, string? model = null)
    {
        var plate = registrationPlate?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(plate) || plate.Length > MaxRegistrationPlateLength || plate.Contains('\0'))
            throw new BusinessException(FleetErrors.InvalidVehicle);

        var trimmedModel = model?.Trim();
        if (trimmedModel is not null && (trimmedModel.Length > MaxModelLength || trimmedModel.Contains('\0')))
            throw new BusinessException(FleetErrors.InvalidVehicleModel);

        RegistrationPlate = plate;
        if (trimmedModel is not null)
            Model = trimmedModel.Length == 0 ? null : trimmedModel;
    }
}
