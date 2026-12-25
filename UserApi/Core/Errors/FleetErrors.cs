namespace UserApi.Core.Errors;

public static class FleetErrors
{
    public static readonly ErrorDefinition DriverNotFound =
        new("FLEET_DRIVER_NOT_FOUND", "راننده یافت نشد.");

    public static readonly ErrorDefinition VehicleNotFound =
        new("FLEET_VEHICLE_NOT_FOUND", "خودرو یافت نشد.");

    public static readonly ErrorDefinition LicenseAlreadyExists =
        new("FLEET_DRIVER_LICENSE_ALREADY_EXISTS", "شماره گواهینامه قبلاً ثبت شده است.");

    public static readonly ErrorDefinition PlateAlreadyExists =
        new("FLEET_VEHICLE_PLATE_ALREADY_EXISTS", "پلاک خودرو قبلاً ثبت شده است.");

    public static readonly ErrorDefinition InvalidDriver =
        new("FLEET_DRIVER_INVALID", "نام راننده و شماره گواهینامه باید معتبر باشند.");

    public static readonly ErrorDefinition InvalidVehicle =
        new("FLEET_VEHICLE_INVALID", "پلاک خودرو باید معتبر باشد.");

    public static readonly ErrorDefinition InvalidVehicleModel =
        new("FLEET_VEHICLE_MODEL_INVALID", "مدل خودرو باید معتبر باشد.");

    public static readonly ErrorDefinition InvalidAssignments =
        new("FLEET_ASSIGNMENTS_INVALID", "شناسه خودرو و محدوده باید عددی مثبت باشد.");

    public static readonly ErrorDefinition ServiceAreaUnavailable =
        new("FLEET_SERVICE_AREA_UNAVAILABLE", "فقط محدوده‌های فعال و موجود را می‌توان به راننده اختصاص داد.");

    public static readonly ErrorDefinition MissionAssignmentInUse =
        new("FLEET_ASSIGNMENT_IN_USE",
            "Release the Fleet mission assignment before removing this driver, vehicle or service area assignment.");
}
