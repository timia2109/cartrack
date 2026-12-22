using CarTrack.Domain.Images;
using CarTrack.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarTrack.Infrastructure.Persistence.Images;

internal sealed class VehicleImageConfiguration : IEntityTypeConfiguration<VehicleImage>
{
    public void Configure(EntityTypeBuilder<VehicleImage> builder)
    {
        builder.ToTable("VehicleImages", table =>
        {
            table.HasCheckConstraint("CK_VehicleImages_Deletion", "(\"DeletedAt\" IS NULL AND \"DeletionOperationId\" IS NULL) OR (\"DeletedAt\" IS NOT NULL AND \"DeletionOperationId\" IS NOT NULL AND NOT \"IsPrimary\")");
            table.HasCheckConstraint("CK_VehicleImages_Dimensions", "\"Width\" > 0 AND \"Height\" > 0");
            table.HasCheckConstraint("CK_VehicleImages_Source", """
                ("Source" = 'Upload' AND "PublicContentId" IS NULL AND "PrivateWebp" IS NOT NULL AND "PrivateThumbnailWebp" IS NOT NULL
                 AND octet_length("PrivateWebp") > 0 AND octet_length("PrivateThumbnailWebp") > 0
                 AND "SourceTitle" IS NULL AND "SourceUrl" IS NULL AND "Author" IS NULL AND "LicenseName" IS NULL AND "LicenseUrl" IS NULL AND "Credit" IS NULL AND "Changes" IS NULL)
                OR ("Source" = 'Wikimedia' AND "PublicContentId" IS NOT NULL AND "PrivateWebp" IS NULL AND "PrivateThumbnailWebp" IS NULL
                 AND "SourceTitle" IS NOT NULL AND length(btrim("SourceTitle")) > 0 AND "SourceUrl" IS NOT NULL AND length(btrim("SourceUrl")) > 0
                 AND "Author" IS NOT NULL AND length(btrim("Author")) > 0 AND "LicenseName" IS NOT NULL AND length(btrim("LicenseName")) > 0
                 AND "LicenseUrl" IS NOT NULL AND length(btrim("LicenseUrl")) > 0 AND "Changes" IS NOT NULL AND length(btrim("Changes")) > 0)
                """);
        });
        builder.HasKey(image => image.Id);
        builder.Property(image => image.Id).ValueGeneratedNever();
        builder.Property(image => image.Version).IsConcurrencyToken();
        builder.Property(image => image.Source).HasConversion<string>();
        builder.HasOne<Vehicle>().WithMany().HasForeignKey(image => new { image.VehicleId, image.UserId })
            .HasPrincipalKey(vehicle => new { vehicle.Id, vehicle.UserId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PublicVehicleImageContent>().WithMany().HasForeignKey(image => image.PublicContentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(image => new { image.VehicleId, image.UserId });
        builder.HasIndex(image => new { image.VehicleId, image.SharedImageId }).IsUnique();
        builder.HasIndex(image => image.VehicleId).IsUnique().HasFilter("\"IsPrimary\"");
    }
}

internal sealed class PublicVehicleImageContentConfiguration : IEntityTypeConfiguration<PublicVehicleImageContent>
{
    public void Configure(EntityTypeBuilder<PublicVehicleImageContent> builder)
    {
        builder.ToTable("PublicVehicleImageContents", table =>
        {
            table.HasCheckConstraint("CK_PublicVehicleImageContents_Bytes", "octet_length(\"Webp\") > 0 AND octet_length(\"ThumbnailWebp\") > 0 AND \"Width\" > 0 AND \"Height\" > 0");
            table.HasCheckConstraint("CK_PublicVehicleImageContents_Hash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
        });
        builder.HasKey(content => content.Id);
        builder.Property(content => content.Id).ValueGeneratedNever();
        builder.Property(content => content.ContentHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(content => content.ContentHash).IsUnique();
    }
}
