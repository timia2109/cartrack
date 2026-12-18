using CarTrack.Domain.History;
using CarTrack.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarTrack.Infrastructure.Persistence.History;

internal sealed class DrivingEventConfiguration : IEntityTypeConfiguration<DrivingEvent>
{
    public void Configure(EntityTypeBuilder<DrivingEvent> builder)
    {
        builder.ToTable("DrivingEvents", table =>
        {
            table.HasCheckConstraint("CK_DrivingEvents_Date", HistoricalDateColumns.ValidComponents("Date"));
            table.HasCheckConstraint("CK_DrivingEvents_EndDate", HistoricalDateColumns.ValidComponents("EndDate"));
            table.HasCheckConstraint("CK_DrivingEvents_EndRequiresStart", "\"EndDateYear\" IS NULL OR \"DateYear\" IS NOT NULL");
            table.HasCheckConstraint("CK_DrivingEvents_DateOrder", $"({HistoricalDateColumns.LatestDate("EndDate")}) >= {HistoricalDateColumns.EarliestDate("Date")}");
            table.HasCheckConstraint("CK_DrivingEvents_Distances", "\"StartOdometerKm\" >= 0 AND \"EndOdometerKm\" >= 0 AND \"ManualDistanceKm\" >= 0");
            table.HasCheckConstraint("CK_DrivingEvents_ManualDistanceAlternative", """
                "ManualDistanceKm" IS NULL OR "StartOdometerKm" IS NULL OR "EndOdometerKm" IS NULL OR "EndOdometerKm" < "StartOdometerKm"
                """);
            table.HasCheckConstraint("CK_DrivingEvents_UsageType", """
                "UsageType" IN ('OwnVehicle', 'RentalCar', 'CarSharing', 'CompanyCar', 'PoolVehicle', 'PrivateLoan', 'TestDrive', 'WorkshopReplacement', 'DrivingSchool', 'Event', 'Other')
                """);
            table.HasCheckConstraint("CK_DrivingEvents_OtherUsage", "\"OtherUsageDescription\" IS NULL OR \"UsageType\" IS NOT DISTINCT FROM 'Other'");
            table.HasCheckConstraint("CK_DrivingEvents_Lifecycle", """
                "CreatedAt" <= "UpdatedAt" AND
                (("DeletedAt" IS NULL AND "DeletionOperationId" IS NULL) OR
                 ("DeletedAt" IS NOT NULL AND "DeletionOperationId" IS NOT NULL AND "DeletedAt" >= "CreatedAt" AND "DeletedAt" <= "UpdatedAt"))
                """);
        });
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).ValueGeneratedNever();
        builder.Property(entry => entry.Version).IsConcurrencyToken();
        builder.HasAlternateKey(entry => new { entry.Id, entry.UserId });
        builder.HasOne<Vehicle>().WithMany().HasForeignKey(entry => new { entry.VehicleId, entry.UserId })
            .HasPrincipalKey(vehicle => new { vehicle.Id, vehicle.UserId }).OnDelete(DeleteBehavior.Cascade);
        builder.Property(entry => entry.UsageType).HasConversion<string>().HasMaxLength(24);
        builder.Ignore(entry => entry.Date);
        builder.Ignore(entry => entry.EndDate);
        builder.Ignore(entry => entry.Distance);
        builder.HasIndex(entry => new { entry.UserId, entry.DeletedAt, entry.DateYear, entry.DateMonth, entry.DateDay });
        builder.HasIndex(entry => new { entry.VehicleId, entry.UserId, entry.DeletedAt });
    }
}
