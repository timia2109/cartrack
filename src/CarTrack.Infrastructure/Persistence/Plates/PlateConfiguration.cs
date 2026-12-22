using CarTrack.Domain.History;
using CarTrack.Domain.Plates;
using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence.History;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Plates;

internal static class PlateConfiguration
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        var plates = modelBuilder.Entity<LicensePlate>();
        plates.ToTable("LicensePlates", table =>
        {
            table.HasCheckConstraint("CK_LicensePlates_Country", "\"CountryCode\" ~ '^[A-Z]{2}$'");
            table.HasCheckConstraint("CK_LicensePlates_Values", "length(\"DisplayValue\") > 0 AND length(\"NormalizedValue\") > 0 AND length(\"CanonicalValue\") > 0");
        });
        plates.HasKey(plate => plate.Id);
        plates.Property(plate => plate.Id).ValueGeneratedNever();
        plates.HasAlternateKey(plate => new { plate.Id, plate.UserId });
        plates.HasOne<CarTrackUser>().WithMany().HasForeignKey(plate => plate.UserId).OnDelete(DeleteBehavior.Restrict);
        plates.Property(plate => plate.CountryCode).HasMaxLength(2);
        plates.HasIndex(plate => new { plate.UserId, plate.CountryCode, plate.NormalizedValue });
        plates.HasIndex(plate => new { plate.UserId, plate.CountryCode, plate.CanonicalValue }).IsUnique()
            .HasFilter("\"CanonicalValue\" IS NOT NULL");

        var assignments = modelBuilder.Entity<PlateAssignment>();
        assignments.ToTable("PlateAssignments", table =>
        {
            table.HasCheckConstraint("CK_PlateAssignments_From", HistoricalDateColumns.ValidComponents("ValidFrom"));
            table.HasCheckConstraint("CK_PlateAssignments_Until", HistoricalDateColumns.ValidComponents("ValidUntil"));
            table.HasCheckConstraint("CK_PlateAssignments_DateOrder", $"({HistoricalDateColumns.LatestDate("ValidUntil")}) >= {HistoricalDateColumns.EarliestDate("ValidFrom")}");
            table.HasCheckConstraint("CK_PlateAssignments_Transition", """
                ("TransitionFromAssignmentId" IS NULL AND "TransitionOn" IS NULL) OR
                ("TransitionFromAssignmentId" IS NOT NULL AND "TransitionFromAssignmentId" <> "Id" AND "TransitionOn" IS NOT NULL AND
                 "ValidFromMonth" IS NOT NULL AND "ValidFromDay" IS NOT NULL AND
                 "TransitionOn" = make_date("ValidFromYear", "ValidFromMonth", "ValidFromDay"))
                """);
            table.HasCheckConstraint("CK_PlateAssignments_Lifecycle", """
                "CreatedAt" <= "UpdatedAt" AND
                (("DeletedAt" IS NULL AND "DeletionOperationId" IS NULL) OR
                 ("DeletedAt" IS NOT NULL AND "DeletionOperationId" IS NOT NULL AND "DeletedAt" >= "CreatedAt" AND "DeletedAt" <= "UpdatedAt"))
                """);
        });
        assignments.HasKey(assignment => assignment.Id);
        assignments.Property(assignment => assignment.Id).ValueGeneratedNever();
        assignments.Property(assignment => assignment.Version).IsConcurrencyToken();
        assignments.HasAlternateKey(assignment => new { assignment.Id, assignment.UserId });
        assignments.HasOne<Vehicle>().WithMany().HasForeignKey(assignment => new { assignment.VehicleId, assignment.UserId })
            .HasPrincipalKey(vehicle => new { vehicle.Id, vehicle.UserId }).OnDelete(DeleteBehavior.Cascade);
        assignments.HasOne<LicensePlate>().WithMany().HasForeignKey(assignment => new { assignment.LicensePlateId, assignment.UserId })
            .HasPrincipalKey(plate => new { plate.Id, plate.UserId }).OnDelete(DeleteBehavior.Restrict);
        assignments.HasOne<PlateAssignment>().WithMany().HasForeignKey(assignment => new { assignment.TransitionFromAssignmentId, assignment.UserId })
            .HasPrincipalKey(previous => new { previous.Id, previous.UserId }).OnDelete(DeleteBehavior.NoAction);
        assignments.Ignore(assignment => assignment.ValidFrom);
        assignments.Ignore(assignment => assignment.ValidUntil);
        assignments.HasIndex(assignment => new { assignment.UserId, assignment.VehicleId, assignment.DeletedAt });
        assignments.HasIndex(assignment => new { assignment.VehicleId, assignment.SharedAssignmentId }).IsUnique();
        assignments.HasIndex(assignment => new { assignment.UserId, assignment.LicensePlateId, assignment.DeletedAt });

        var observations = modelBuilder.Entity<PlateObservation>();
        observations.ToTable("PlateObservations", table => table.HasCheckConstraint("CK_PlateObservations_Lifecycle", """
            "CreatedAt" <= "UpdatedAt" AND
            (("DeletedAt" IS NULL AND "DeletionOperationId" IS NULL) OR
             ("DeletedAt" IS NOT NULL AND "DeletionOperationId" IS NOT NULL AND "DeletedAt" >= "CreatedAt" AND "DeletedAt" <= "UpdatedAt"))
            """));
        observations.HasKey(observation => observation.Id);
        observations.Property(observation => observation.Id).ValueGeneratedNever();
        observations.Property(observation => observation.Version).IsConcurrencyToken();
        observations.HasOne<DrivingEvent>().WithMany().HasForeignKey(observation => new { observation.DrivingEventId, observation.UserId })
            .HasPrincipalKey(entry => new { entry.Id, entry.UserId }).OnDelete(DeleteBehavior.Cascade);
        observations.HasOne<LicensePlate>().WithMany().HasForeignKey(observation => new { observation.LicensePlateId, observation.UserId })
            .HasPrincipalKey(plate => new { plate.Id, plate.UserId }).OnDelete(DeleteBehavior.Restrict);
        observations.HasIndex(observation => new { observation.UserId, observation.LicensePlateId, observation.DeletedAt });
        observations.HasIndex(observation => new { observation.DrivingEventId, observation.LicensePlateId }).IsUnique()
            .HasFilter("\"DeletedAt\" IS NULL");
    }
}
