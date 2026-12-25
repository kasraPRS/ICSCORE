using Microsoft.EntityFrameworkCore;
using UserApi.Core.Models.Kivo;

namespace UserApi.Data;

internal static class KivoModelConfiguration
{
    internal static void ConfigureKivo(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<KivoUnit>(unit =>
        {
            unit.Property(x => x.Name).HasMaxLength(100);
            unit.Property(x => x.KeyHash).HasMaxLength(64);
            unit.Property(x => x.Lifecycle).HasMaxLength(16);
            unit.HasIndex(x => x.DriverId).IsUnique();
            unit.HasIndex(x => x.VehicleId).IsUnique();
            // Retained assignment IDs are archive values independent of live Fleet associations.
            unit.HasIndex(x => new { x.DriverId, x.ServiceAreaId });
            unit.HasIndex(x => new { x.DriverId, x.VehicleId });
            unit.ToTable(t => {
                t.HasCheckConstraint("CK_KivoUnits_Lifecycle",
                    "\"Lifecycle\" IN ('Registered','Configured','Paired','Active','Inactive')");
                t.HasCheckConstraint("CK_KivoUnits_Configuration",
                    "\"Lifecycle\" = 'Registered' OR (\"DriverId\" IS NOT NULL AND \"VehicleId\" IS NOT NULL AND \"ServiceAreaId\" IS NOT NULL AND \"ShiftStart\" IS NOT NULL AND \"ShiftEnd\" IS NOT NULL AND \"ShiftEnd\" > \"ShiftStart\" AND \"ConfigurationVersion\" > 0)");
                t.HasCheckConstraint("CK_KivoUnits_Pairing",
                    "\"Lifecycle\" NOT IN ('Paired','Active') OR (\"PairedAt\" IS NOT NULL AND \"AppliedConfigurationVersion\" = \"ConfigurationVersion\")");
            });
        });
        modelBuilder.Entity<KivoLifecycleEvent>(history =>
        {
            history.Property(x => x.Lifecycle).HasMaxLength(16);
            history.Property(x => x.Action).HasMaxLength(40);
            history.HasOne<KivoUnit>().WithMany().HasForeignKey(x => x.UnitId);
            history.HasIndex(x => new { x.UnitId, x.At });
        });
        modelBuilder.Entity<KivoPlan>(plan =>
        {
            plan.HasKey(x => new { x.UnitId, x.Revision });
            plan.HasOne(x => x.Unit).WithMany().HasForeignKey(x => x.UnitId);
            plan.Property(x => x.AreasJson).HasColumnType("jsonb");
            plan.Property(x => x.CostMode).HasMaxLength(24);
        });
        modelBuilder.Entity<KivoStop>(stop =>
        {
            stop.HasKey(x => new { x.UnitId, x.Revision, x.OrderId });
            stop.HasOne(x => x.Plan).WithMany(x => x.Stops).HasForeignKey(x => new { x.UnitId, x.Revision });
            stop.HasIndex(x => x.OrderId);
            stop.HasIndex(x => x.OrderId, "CurrentOrder").IsUnique()
                .HasFilter("\"IsCurrent\" AND \"CompletedAt\" IS NULL")
                .HasDatabaseName("IX_KivoStops_CurrentOrder");
        });
        modelBuilder.Entity<KivoEvent>(sample =>
        {
            sample.Property(x => x.Boot).HasMaxLength(16);
            sample.HasIndex(x => new { x.UnitId, x.Boot, x.Sequence }).IsUnique();
            sample.HasIndex(x => new { x.UnitId, x.At });
            sample.HasOne<KivoUnit>().WithMany().HasForeignKey(x => x.UnitId);
        });
        modelBuilder.Entity<KivoAlert>(alert =>
        {
            alert.HasOne<KivoUnit>().WithMany().HasForeignKey(x => x.UnitId);
            alert.HasIndex(x => new { x.UnitId, x.Revision, x.OutsideSince }).IsUnique();
            alert.HasIndex(x => x.ReportedAt);
        });
    }
}
