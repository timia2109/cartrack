using CarTrack.Domain.Sharing;
using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence.History;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarTrack.Infrastructure.Persistence.Sharing;

internal sealed class SharingInvitationConfiguration : IEntityTypeConfiguration<SharingInvitation>
{
    public void Configure(EntityTypeBuilder<SharingInvitation> builder)
    {
        builder.ToTable("SharingInvitations", table =>
        {
            table.HasCheckConstraint("CK_SharingInvitations_DifferentUsers", "\"SenderId\" <> \"RecipientId\"");
            table.HasCheckConstraint("CK_SharingInvitations_Kind", """
                ("Kind" = 'Ownership' AND "DrivingEventId" IS NULL AND "DrivingEventVersion" IS NULL) OR
                ("Kind" = 'Drive' AND "DrivingEventId" IS NOT NULL AND "DrivingEventVersion" IS NOT NULL)
                """);
            table.HasCheckConstraint("CK_SharingInvitations_Status", """
                ("Status" = 'Pending' AND "RespondedAt" IS NULL AND "RecipientVehicleId" IS NULL) OR
                ("Status" IN ('Declined', 'Cancelled') AND "RespondedAt" IS NOT NULL AND "RespondedAt" >= "CreatedAt" AND "RecipientVehicleId" IS NULL) OR
                ("Status" = 'Accepted' AND "RespondedAt" IS NOT NULL AND "RespondedAt" >= "CreatedAt" AND "RecipientVehicleId" IS NOT NULL)
                """);
            table.HasCheckConstraint("CK_SharingInvitations_Date", HistoricalDateColumns.ValidComponents("Date"));
            table.HasCheckConstraint("CK_SharingInvitations_EndDate", HistoricalDateColumns.ValidComponents("EndDate"));
        });
        builder.HasKey(invite => invite.Id);
        builder.Property(invite => invite.Id).ValueGeneratedNever();
        builder.Property(invite => invite.Kind).HasConversion<string>().HasMaxLength(16);
        builder.Property(invite => invite.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(invite => invite.UsageType).HasConversion<string>().HasMaxLength(32);
        builder.Property(invite => invite.DistanceKm).HasPrecision(18, 3);
        builder.Ignore(invite => invite.Date);
        builder.Ignore(invite => invite.EndDate);
        builder.HasIndex(invite => new { invite.RecipientId, invite.CreatedAt });
        builder.HasIndex(invite => new { invite.SenderId, invite.CreatedAt });
        builder.HasIndex(invite => new { invite.PhysicalVehicleId, invite.RecipientId }).IsUnique()
            .HasFilter("\"Kind\" = 'Ownership' AND \"Status\" = 'Pending'");
        builder.HasIndex(invite => invite.DrivingEventId).IsUnique()
            .HasFilter("\"Kind\" = 'Drive' AND \"Status\" = 'Pending'");
        builder.HasOne<CarTrackUser>().WithMany().HasForeignKey(invite => invite.SenderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CarTrackUser>().WithMany().HasForeignKey(invite => invite.RecipientId).OnDelete(DeleteBehavior.Restrict);
        // Invitation history is an immutable preview. Source records can later be purged without blocking personal history.
    }
}
