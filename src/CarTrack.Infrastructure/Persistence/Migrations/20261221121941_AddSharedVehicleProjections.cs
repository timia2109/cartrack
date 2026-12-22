using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSharedVehicleProjections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SharedImageId",
                schema: "public",
                table: "VehicleImages",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SharedAssignmentId",
                schema: "public",
                table: "PlateAssignments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RetainedLegacyOdometerJson",
                schema: "public",
                table: "PhysicalVehicles",
                type: "text",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE public."VehicleImages" SET "SharedImageId" = "Id";
                UPDATE public."PlateAssignments" SET "SharedAssignmentId" = "Id";
                """);
            migrationBuilder.AlterColumn<Guid>("SharedImageId", "VehicleImages", "uuid", schema: "public", nullable: false,
                oldClrType: typeof(Guid), oldType: "uuid", oldNullable: true);
            migrationBuilder.AlterColumn<Guid>("SharedAssignmentId", "PlateAssignments", "uuid", schema: "public", nullable: false,
                oldClrType: typeof(Guid), oldType: "uuid", oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_VehicleImages_VehicleId_SharedImageId",
                schema: "public",
                table: "VehicleImages",
                columns: new[] { "VehicleId", "SharedImageId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlateAssignments_VehicleId_SharedAssignmentId",
                schema: "public",
                table: "PlateAssignments",
                columns: new[] { "VehicleId", "SharedAssignmentId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_VehicleImages_VehicleId_SharedImageId",
                schema: "public",
                table: "VehicleImages");

            migrationBuilder.DropIndex(
                name: "IX_PlateAssignments_VehicleId_SharedAssignmentId",
                schema: "public",
                table: "PlateAssignments");

            migrationBuilder.DropColumn(
                name: "SharedImageId",
                schema: "public",
                table: "VehicleImages");

            migrationBuilder.DropColumn(
                name: "SharedAssignmentId",
                schema: "public",
                table: "PlateAssignments");

            migrationBuilder.DropColumn(
                name: "RetainedLegacyOdometerJson",
                schema: "public",
                table: "PhysicalVehicles");
        }
    }
}
