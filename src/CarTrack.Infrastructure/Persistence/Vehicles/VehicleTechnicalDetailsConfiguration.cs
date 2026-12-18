using CarTrack.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarTrack.Infrastructure.Persistence.Vehicles;

internal sealed class VehicleTechnicalDetailsConfiguration : IEntityTypeConfiguration<VehicleTechnicalDetails>
{
    public void Configure(EntityTypeBuilder<VehicleTechnicalDetails> builder)
    {
        builder.ToTable("VehicleTechnicalDetails", table =>
        {
            string[] measurements =
            [
                "DisplacementCc", "PowerKw", "TorqueNm", "BatteryCapacityKWh", "ElectricRangeKm", "ChargingPowerKw",
                "TopSpeedKmh", "Acceleration0To100KmhSeconds", "LengthMm", "WidthMm", "HeightMm", "WheelbaseMm",
                "CurbWeightKg", "GrossVehicleWeightRatingKg", "Cylinders", "GearCount", "DoorCount", "SeatCount",
            ];
            table.HasCheckConstraint("CK_VehicleTechnicalDetails_Measurements",
                string.Join(" AND ", measurements.Select(name => $"\"{name}\" >= 0")));
            table.HasCheckConstraint("CK_VehicleTechnicalDetails_Powertrain", Category<PowertrainType>("PowertrainType", "OtherPowertrainDescription"));
            table.HasCheckConstraint("CK_VehicleTechnicalDetails_Transmission", Category<TransmissionType>("Transmission", "OtherTransmissionDescription"));
            table.HasCheckConstraint("CK_VehicleTechnicalDetails_Drive", Category<VehicleDriveType>("DriveType", "OtherDriveDescription"));
            var sources = Enum.GetNames<EnergySource>();
            var allowedSources = string.Join(", ", sources.Select(source => $"'{source}'"));
            var distinctCount = string.Join(" + ", sources.Select(source => $"(CASE WHEN '{source}' = ANY(\"EnergySources\") THEN 1 ELSE 0 END)"));
            table.HasCheckConstraint("CK_VehicleTechnicalDetails_EnergySources", $"""
                "EnergySources" <@ ARRAY[{allowedSources}]::text[] AND cardinality("EnergySources") = {distinctCount}
                AND ("OtherEnergySourceDescription" IS NULL OR 'Other' = ANY("EnergySources"))
                """);
        });
        builder.HasKey(details => details.VehicleId);
        builder.Property(details => details.VehicleId).ValueGeneratedNever();
        builder.Property(details => details.Version).IsConcurrencyToken();
        builder.HasOne<Vehicle>().WithOne().HasForeignKey<VehicleTechnicalDetails>(details => new { details.VehicleId, details.UserId })
            .HasPrincipalKey<Vehicle>(vehicle => new { vehicle.Id, vehicle.UserId }).OnDelete(DeleteBehavior.Cascade);
        builder.Property(details => details.PowertrainType).HasConversion<string>();
        builder.Property(details => details.Transmission).HasConversion<string>();
        builder.Property(details => details.DriveType).HasConversion<string>();
        builder.Ignore(details => details.EnergySources);
        builder.PrimitiveCollection<EnergySource[]>("energySources").HasColumnName("EnergySources")
            .HasColumnType("text[]").IsRequired().ElementType(element => element.HasConversion<string>());
    }

    private static string Category<T>(string column, string description) where T : struct, Enum =>
        $"\"{column}\" IN ({string.Join(", ", Enum.GetNames<T>().Select(name => $"'{name}'"))}) AND " +
        $"(\"{description}\" IS NULL OR (\"{column}\" IS NOT NULL AND \"{column}\" = 'Other'))";
}
