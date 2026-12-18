using CarTrack.Domain.History;
using CarTrack.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarTrack.Infrastructure.Persistence.History;

internal sealed class OwnershipPeriodConfiguration : IEntityTypeConfiguration<OwnershipPeriod>
{
    public void Configure(EntityTypeBuilder<OwnershipPeriod> builder)
    {
        builder.ToTable("OwnershipPeriods", table =>
        {
            table.HasCheckConstraint("CK_OwnershipPeriods_From", HistoricalDateColumns.ValidComponents("From"));
            table.HasCheckConstraint("CK_OwnershipPeriods_Until", HistoricalDateColumns.ValidComponents("Until"));
            table.HasCheckConstraint("CK_OwnershipPeriods_DateOrder", $"({HistoricalDateColumns.LatestDate("Until")}) >= {HistoricalDateColumns.EarliestDate("From")}");
            table.HasCheckConstraint("CK_OwnershipPeriods_Status", "\"Status\" IN ('Current', 'Ended')");
            table.HasCheckConstraint("CK_OwnershipPeriods_Type", """
                "Type" IN ('Ownership', 'Financing', 'Leasing', 'CarSubscription', 'CompanyCar', 'LongTermRental', 'FamilyVehicle', 'LongTermLoan', 'Other')
                """);
            table.HasCheckConstraint("CK_OwnershipPeriods_Other", "\"OtherDescription\" IS NULL OR \"Type\" IS NOT DISTINCT FROM 'Other'");
            table.HasCheckConstraint("CK_OwnershipPeriods_Transition", """
                ("TransitionFromPeriodId" IS NULL AND "TransitionOn" IS NULL) OR
                ("TransitionFromPeriodId" IS NOT NULL AND "TransitionFromPeriodId" <> "Id" AND "TransitionOn" IS NOT NULL AND
                 "FromYear" IS NOT NULL AND "FromMonth" IS NOT NULL AND "FromDay" IS NOT NULL AND
                 "TransitionOn" = make_date("FromYear", "FromMonth", "FromDay"))
                """);
            table.HasCheckConstraint("CK_OwnershipPeriods_Lifecycle", """
                "CreatedAt" <= "UpdatedAt" AND
                (("DeletedAt" IS NULL AND "DeletionOperationId" IS NULL) OR
                 ("DeletedAt" IS NOT NULL AND "DeletionOperationId" IS NOT NULL AND "DeletedAt" >= "CreatedAt" AND "DeletedAt" <= "UpdatedAt"))
                """);
        });
        builder.HasKey(period => period.Id);
        builder.Property(period => period.Id).ValueGeneratedNever();
        builder.Property(period => period.Version).IsConcurrencyToken();
        builder.HasAlternateKey(period => new { period.Id, period.UserId });
        builder.HasAlternateKey(period => new { period.Id, period.UserId, period.VehicleId });
        builder.HasOne<Vehicle>().WithMany().HasForeignKey(period => new { period.VehicleId, period.UserId })
            .HasPrincipalKey(vehicle => new { vehicle.Id, vehicle.UserId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<OwnershipPeriod>().WithMany().HasForeignKey(period => new { period.TransitionFromPeriodId, period.UserId, period.VehicleId })
            .HasPrincipalKey(previous => new { previous.Id, previous.UserId, previous.VehicleId }).OnDelete(DeleteBehavior.NoAction);
        builder.Property(period => period.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(period => period.Type).HasConversion<string>().HasMaxLength(24);
        builder.Ignore(period => period.From);
        builder.Ignore(period => period.Until);
        builder.HasIndex(period => new { period.UserId, period.DeletedAt, period.FromYear, period.FromMonth, period.FromDay });
        builder.HasIndex(period => new { period.VehicleId, period.UserId, period.DeletedAt });
    }
}
