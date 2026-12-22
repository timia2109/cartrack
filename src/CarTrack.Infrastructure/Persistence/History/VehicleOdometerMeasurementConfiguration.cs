using CarTrack.Domain.History;
using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarTrack.Infrastructure.Persistence.History;

internal sealed class VehicleOdometerMeasurementConfiguration : IEntityTypeConfiguration<VehicleOdometerMeasurement>
{
    public void Configure(EntityTypeBuilder<VehicleOdometerMeasurement> builder)
    {
        builder.ToTable("VehicleOdometerMeasurements", table => table.HasCheckConstraint("CK_VehicleOdometerMeasurements_Kilometers", "\"Kilometers\" >= 0"));
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).ValueGeneratedNever();
        builder.HasOne<PhysicalVehicle>().WithMany().HasForeignKey(row => row.PhysicalVehicleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CarTrackUser>().WithMany().HasForeignKey(row => row.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(row => new { row.PhysicalVehicleId, row.RecordedByUserId, row.RequestId }).IsUnique();
    }
}
