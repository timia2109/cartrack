using CarTrack.Domain.Catalog;
using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence.History;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarTrack.Infrastructure.Persistence.Vehicles;

internal sealed class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.ToTable("Vehicles", table =>
        {
            table.HasCheckConstraint("CK_Vehicles_Names", "length(btrim(\"ManufacturerName\")) > 0 AND length(btrim(\"ModelName\")) > 0");
            table.HasCheckConstraint("CK_Vehicles_Vin", "\"Vin\" IS NULL OR length(\"Vin\") > 0");
            table.HasCheckConstraint("CK_Vehicles_Years", "\"ModelYear\" BETWEEN 1 AND 9999 AND \"BuildYear\" BETWEEN 1 AND 9999");
            table.HasCheckConstraint("CK_Vehicles_FirstRegistration", HistoricalDateColumns.ValidComponents("FirstRegistration"));
            table.HasCheckConstraint("CK_Vehicles_CatalogOptions", """
                "CatalogModelId" IS NOT NULL OR ("CatalogModelYearId" IS NULL AND "CatalogGenerationId" IS NULL AND "CatalogFaceliftId" IS NULL)
                """);
            table.HasCheckConstraint("CK_Vehicles_Lifecycle", """
                "CreatedAt" <= "UpdatedAt" AND
                (("DeletedAt" IS NULL AND "DeletionOperationId" IS NULL) OR
                 ("DeletedAt" IS NOT NULL AND "DeletionOperationId" IS NOT NULL AND "DeletedAt" >= "CreatedAt" AND "DeletedAt" <= "UpdatedAt"))
                """);
        });
        builder.HasKey(vehicle => vehicle.Id);
        builder.Property(vehicle => vehicle.Id).ValueGeneratedNever();
        builder.Property(vehicle => vehicle.Version).IsConcurrencyToken();
        builder.HasAlternateKey(vehicle => new { vehicle.Id, vehicle.UserId });
        builder.Ignore(vehicle => vehicle.FirstRegistration);
        builder.HasIndex(vehicle => new { vehicle.UserId, vehicle.DeletedAt });
        builder.HasIndex(vehicle => new { vehicle.PhysicalVehicleId, vehicle.UserId }).IsUnique();
        builder.HasIndex(vehicle => new { vehicle.UserId, vehicle.Vin }).IsUnique()
            .HasFilter("\"DeletedAt\" IS NULL AND \"Vin\" IS NOT NULL");
        builder.HasOne<CarTrackUser>().WithMany().HasForeignKey(vehicle => vehicle.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(vehicle => vehicle.PhysicalIdentity).WithMany().HasForeignKey(vehicle => vehicle.PhysicalVehicleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CatalogModel>().WithMany().HasForeignKey(vehicle => vehicle.CatalogModelId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CatalogIdentity>().WithMany().HasForeignKey(vehicle => vehicle.CatalogGenerationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CatalogIdentity>().WithMany().HasForeignKey(vehicle => vehicle.CatalogFaceliftId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CatalogModelYear>().WithMany().HasForeignKey(vehicle => new { vehicle.CatalogModelYearId, vehicle.CatalogModelId })
            .HasPrincipalKey(year => new { year.Id, year.ModelId }).OnDelete(DeleteBehavior.Restrict);
    }
}
