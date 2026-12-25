using Microsoft.EntityFrameworkCore;
using UserApi.Core.Domain.Fleet;

namespace UserApi.Data;

internal static class FleetMissionModelConfiguration
{
    internal static void ConfigureFleetMissions(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FleetMission>(mission =>
        {
            mission.Property(x => x.Name).HasMaxLength(100);
            mission.Property(x => x.Status).HasMaxLength(16);
            mission.HasIndex(x => x.DriverId).IsUnique();
            mission.HasIndex(x => x.VehicleId).IsUnique();
            mission.HasOne<DriverVehicle>().WithMany().HasForeignKey(x => new { x.DriverId, x.VehicleId })
                .OnDelete(DeleteBehavior.Restrict);
            mission.HasOne<DriverServiceArea>().WithMany().HasForeignKey(x => new { x.DriverId, x.ServiceAreaId })
                .OnDelete(DeleteBehavior.Restrict);
            mission.ToTable(table => table.HasCheckConstraint("CK_FleetMissions_Assignment",
                """
                ("Status" = 'Released' AND "DriverId" IS NULL AND "VehicleId" IS NULL AND "ServiceAreaId" IS NULL
                    AND "ShiftStart" IS NULL AND "ShiftEnd" IS NULL)
                OR ("Status" IN ('Configured','Active','Inactive') AND "DriverId" IS NOT NULL
                    AND "VehicleId" IS NOT NULL AND "ServiceAreaId" IS NOT NULL
                    AND "ShiftStart" IS NOT NULL AND "ShiftEnd" IS NOT NULL AND "ShiftEnd" > "ShiftStart")
                """));
        });
        modelBuilder.Entity<FleetMissionEvent>(history =>
        {
            history.Property(x => x.Status).HasMaxLength(16);
            history.Property(x => x.Action).HasMaxLength(40);
            history.HasOne<FleetMission>().WithMany().HasForeignKey(x => x.MissionId);
            history.HasIndex(x => new { x.MissionId, x.At });
        });
        modelBuilder.Entity<FleetMissionPlan>(plan =>
        {
            plan.HasKey(x => new { x.MissionId, x.Revision });
            plan.HasOne<FleetMission>().WithMany().HasForeignKey(x => x.MissionId);
            plan.Property(x => x.AreasJson).HasColumnType("jsonb");
            plan.Property(x => x.CostMode).HasMaxLength(24);
        });
        modelBuilder.Entity<FleetMissionStop>(stop =>
        {
            stop.HasKey(x => new { x.MissionId, x.Revision, x.OrderId });
            stop.HasOne<FleetMissionPlan>().WithMany(x => x.Stops).HasForeignKey(x => new { x.MissionId, x.Revision });
            stop.HasIndex(x => x.OrderId);
            stop.HasIndex(x => x.OrderId, "CurrentFleetOrder").IsUnique()
                .HasFilter("\"IsCurrent\" AND \"CompletedAt\" IS NULL")
                .HasDatabaseName("IX_FleetMissionStops_CurrentOrder");
        });
    }
}
