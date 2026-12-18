using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVehicleTechnicalDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VehicleTechnicalDetails",
                schema: "public",
                columns: table => new
                {
                    VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                    DisplacementCc = table.Column<decimal>(type: "numeric", nullable: true),
                    PowerKw = table.Column<decimal>(type: "numeric", nullable: true),
                    PowertrainType = table.Column<string>(type: "text", nullable: true),
                    OtherPowertrainDescription = table.Column<string>(type: "text", nullable: true),
                    OtherEnergySourceDescription = table.Column<string>(type: "text", nullable: true),
                    Transmission = table.Column<string>(type: "text", nullable: true),
                    OtherTransmissionDescription = table.Column<string>(type: "text", nullable: true),
                    DriveType = table.Column<string>(type: "text", nullable: true),
                    OtherDriveDescription = table.Column<string>(type: "text", nullable: true),
                    EngineCode = table.Column<string>(type: "text", nullable: true),
                    Cylinders = table.Column<int>(type: "integer", nullable: true),
                    TorqueNm = table.Column<decimal>(type: "numeric", nullable: true),
                    GearCount = table.Column<int>(type: "integer", nullable: true),
                    BatteryCapacityKWh = table.Column<decimal>(type: "numeric", nullable: true),
                    ElectricRangeKm = table.Column<decimal>(type: "numeric", nullable: true),
                    ChargingPowerKw = table.Column<decimal>(type: "numeric", nullable: true),
                    TopSpeedKmh = table.Column<decimal>(type: "numeric", nullable: true),
                    Acceleration0To100KmhSeconds = table.Column<decimal>(type: "numeric", nullable: true),
                    LengthMm = table.Column<decimal>(type: "numeric", nullable: true),
                    WidthMm = table.Column<decimal>(type: "numeric", nullable: true),
                    HeightMm = table.Column<decimal>(type: "numeric", nullable: true),
                    WheelbaseMm = table.Column<decimal>(type: "numeric", nullable: true),
                    CurbWeightKg = table.Column<decimal>(type: "numeric", nullable: true),
                    GrossVehicleWeightRatingKg = table.Column<decimal>(type: "numeric", nullable: true),
                    BodyStyle = table.Column<string>(type: "text", nullable: true),
                    DoorCount = table.Column<int>(type: "integer", nullable: true),
                    SeatCount = table.Column<int>(type: "integer", nullable: true),
                    EnergySources = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VehicleTechnicalDetails", x => x.VehicleId);
                    table.CheckConstraint("CK_VehicleTechnicalDetails_Drive", "\"DriveType\" IN ('FrontWheelDrive', 'RearWheelDrive', 'AllWheelDrive', 'PartTimeFourWheelDrive', 'Other') AND (\"OtherDriveDescription\" IS NULL OR (\"DriveType\" IS NOT NULL AND \"DriveType\" = 'Other'))");
                    table.CheckConstraint("CK_VehicleTechnicalDetails_EnergySources", "\"EnergySources\" <@ ARRAY['Gasoline', 'Diesel', 'Electricity', 'Lpg', 'Cng', 'Hydrogen', 'Ethanol', 'Other']::text[] AND cardinality(\"EnergySources\") = (CASE WHEN 'Gasoline' = ANY(\"EnergySources\") THEN 1 ELSE 0 END) + (CASE WHEN 'Diesel' = ANY(\"EnergySources\") THEN 1 ELSE 0 END) + (CASE WHEN 'Electricity' = ANY(\"EnergySources\") THEN 1 ELSE 0 END) + (CASE WHEN 'Lpg' = ANY(\"EnergySources\") THEN 1 ELSE 0 END) + (CASE WHEN 'Cng' = ANY(\"EnergySources\") THEN 1 ELSE 0 END) + (CASE WHEN 'Hydrogen' = ANY(\"EnergySources\") THEN 1 ELSE 0 END) + (CASE WHEN 'Ethanol' = ANY(\"EnergySources\") THEN 1 ELSE 0 END) + (CASE WHEN 'Other' = ANY(\"EnergySources\") THEN 1 ELSE 0 END)\nAND (\"OtherEnergySourceDescription\" IS NULL OR 'Other' = ANY(\"EnergySources\"))");
                    table.CheckConstraint("CK_VehicleTechnicalDetails_Measurements", "\"DisplacementCc\" >= 0 AND \"PowerKw\" >= 0 AND \"TorqueNm\" >= 0 AND \"BatteryCapacityKWh\" >= 0 AND \"ElectricRangeKm\" >= 0 AND \"ChargingPowerKw\" >= 0 AND \"TopSpeedKmh\" >= 0 AND \"Acceleration0To100KmhSeconds\" >= 0 AND \"LengthMm\" >= 0 AND \"WidthMm\" >= 0 AND \"HeightMm\" >= 0 AND \"WheelbaseMm\" >= 0 AND \"CurbWeightKg\" >= 0 AND \"GrossVehicleWeightRatingKg\" >= 0 AND \"Cylinders\" >= 0 AND \"GearCount\" >= 0 AND \"DoorCount\" >= 0 AND \"SeatCount\" >= 0");
                    table.CheckConstraint("CK_VehicleTechnicalDetails_Powertrain", "\"PowertrainType\" IN ('Combustion', 'BatteryElectric', 'MildHybrid', 'FullHybrid', 'PlugInHybrid', 'RangeExtender', 'FuelCell', 'Other') AND (\"OtherPowertrainDescription\" IS NULL OR (\"PowertrainType\" IS NOT NULL AND \"PowertrainType\" = 'Other'))");
                    table.CheckConstraint("CK_VehicleTechnicalDetails_Transmission", "\"Transmission\" IN ('Manual', 'Automatic', 'DualClutch', 'AutomatedManual', 'ContinuouslyVariable', 'SingleSpeed', 'Other') AND (\"OtherTransmissionDescription\" IS NULL OR (\"Transmission\" IS NOT NULL AND \"Transmission\" = 'Other'))");
                    table.ForeignKey(
                        name: "FK_VehicleTechnicalDetails_Vehicles_VehicleId_UserId",
                        columns: x => new { x.VehicleId, x.UserId },
                        principalSchema: "public",
                        principalTable: "Vehicles",
                        principalColumns: new[] { "Id", "UserId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VehicleTechnicalDetails_VehicleId_UserId",
                schema: "public",
                table: "VehicleTechnicalDetails",
                columns: new[] { "VehicleId", "UserId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VehicleTechnicalDetails",
                schema: "public");
        }
    }
}
