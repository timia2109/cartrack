using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVehicleOdometerMeasurements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VehicleOdometerMeasurements",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PhysicalVehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kilometers = table.Column<decimal>(type: "numeric", nullable: false),
                    MeasuredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VehicleOdometerMeasurements", x => x.Id);
                    table.CheckConstraint("CK_VehicleOdometerMeasurements_Kilometers", "\"Kilometers\" >= 0");
                    table.ForeignKey(
                        name: "FK_VehicleOdometerMeasurements_PhysicalVehicles_PhysicalVehicl~",
                        column: x => x.PhysicalVehicleId,
                        principalSchema: "public",
                        principalTable: "PhysicalVehicles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_VehicleOdometerMeasurements_Users_RecordedByUserId",
                        column: x => x.RecordedByUserId,
                        principalSchema: "public",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VehicleOdometerMeasurements_PhysicalVehicleId_RecordedByUse~",
                schema: "public",
                table: "VehicleOdometerMeasurements",
                columns: new[] { "PhysicalVehicleId", "RecordedByUserId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VehicleOdometerMeasurements_RecordedByUserId",
                schema: "public",
                table: "VehicleOdometerMeasurements",
                column: "RecordedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VehicleOdometerMeasurements",
                schema: "public");
        }
    }
}
