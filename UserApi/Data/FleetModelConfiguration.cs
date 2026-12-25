using Microsoft.EntityFrameworkCore;
using UserApi.Core.Domain.Fleet;

namespace UserApi.Data;

internal static class FleetModelConfiguration
{
    internal const string DriverLicenseIndex = "IX_Drivers_LicenseNumber";
    internal const string VehiclePlateIndex = "IX_Vehicles_RegistrationPlate";
    internal const string AssignmentDriverForeignKey = "FK_DriverVehicles_Drivers_DriverId";
    internal const string AssignmentVehicleForeignKey = "FK_DriverVehicles_Vehicles_VehicleId";

    internal static void ConfigureFleet(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Driver>(driver =>
        {
            driver.ToTable("Drivers");
            driver.HasKey(x => x.DriverId);
            driver.Property(x => x.FullName).HasMaxLength(Driver.MaxNameLength).IsRequired();
            driver.Property(x => x.LicenseNumber).HasMaxLength(Driver.MaxLicenseNumberLength).IsRequired();
            driver.HasIndex(x => x.LicenseNumber).IsUnique().HasDatabaseName(DriverLicenseIndex);
        });

        modelBuilder.Entity<Vehicle>(vehicle =>
        {
            vehicle.ToTable("Vehicles");
            vehicle.HasKey(x => x.VehicleId);
            vehicle.Property(x => x.RegistrationPlate).HasMaxLength(Vehicle.MaxRegistrationPlateLength).IsRequired();
            vehicle.Property(x => x.Model).HasMaxLength(Vehicle.MaxModelLength);
            vehicle.HasIndex(x => x.RegistrationPlate).IsUnique().HasDatabaseName(VehiclePlateIndex);
        });

        modelBuilder.Entity<DriverVehicle>(assignment =>
        {
            assignment.ToTable("DriverVehicles");
            assignment.HasKey(x => new { x.DriverId, x.VehicleId });
            assignment.HasOne(x => x.Driver)
                .WithMany(x => x.VehicleAssignments)
                .HasForeignKey(x => x.DriverId)
                .HasConstraintName(AssignmentDriverForeignKey)
                .OnDelete(DeleteBehavior.Cascade);
            assignment.HasOne(x => x.Vehicle)
                .WithMany(x => x.DriverAssignments)
                .HasForeignKey(x => x.VehicleId)
                .HasConstraintName(AssignmentVehicleForeignKey)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DriverServiceArea>(assignment =>
        {
            assignment.ToTable("DriverServiceAreas");
            assignment.HasKey(x => new { x.DriverId, x.ServiceAreaId });
            assignment.HasOne(x => x.Driver)
                .WithMany(x => x.ServiceAreaAssignments)
                .HasForeignKey(x => x.DriverId)
                .OnDelete(DeleteBehavior.Cascade);
            assignment.HasOne(x => x.ServiceArea)
                .WithMany()
                .HasForeignKey(x => x.ServiceAreaId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
