using CarTrack.Domain.History;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarTrack.Infrastructure.Persistence.History;

internal sealed class OdometerReadingConfiguration : IEntityTypeConfiguration<OdometerReading>
{
    public void Configure(EntityTypeBuilder<OdometerReading> builder)
    {
        builder.ToTable("OdometerReadings", table =>
        {
            table.HasCheckConstraint("CK_OdometerReadings_Date", HistoricalDateColumns.ValidComponents("Date"));
            table.HasCheckConstraint("CK_OdometerReadings_Kilometers", "\"Kilometers\" >= 0");
            table.HasCheckConstraint("CK_OdometerReadings_Kind", "\"Kind\" IN ('Takeover', 'Intermediate', 'Return')");
            table.HasCheckConstraint("CK_OdometerReadings_Lifecycle", """
                "CreatedAt" <= "UpdatedAt" AND
                (("DeletedAt" IS NULL AND "DeletionOperationId" IS NULL) OR
                 ("DeletedAt" IS NOT NULL AND "DeletionOperationId" IS NOT NULL AND "DeletedAt" >= "CreatedAt" AND "DeletedAt" <= "UpdatedAt"))
                """);
        });
        builder.HasKey(reading => reading.Id);
        builder.Property(reading => reading.Id).ValueGeneratedNever();
        builder.Property(reading => reading.Version).IsConcurrencyToken();
        builder.HasOne<OwnershipPeriod>().WithMany().HasForeignKey(reading => new { reading.OwnershipPeriodId, reading.UserId })
            .HasPrincipalKey(period => new { period.Id, period.UserId }).OnDelete(DeleteBehavior.Cascade);
        builder.Property(reading => reading.Kind).HasConversion<string>().HasMaxLength(16);
        builder.Ignore(reading => reading.Date);
        builder.HasIndex(reading => new { reading.OwnershipPeriodId, reading.UserId, reading.DeletedAt });
        builder.HasIndex(reading => new { reading.OwnershipPeriodId, reading.Kind }).IsUnique()
            .HasFilter("\"DeletedAt\" IS NULL AND \"Kind\" IN ('Takeover', 'Return')");
    }
}
