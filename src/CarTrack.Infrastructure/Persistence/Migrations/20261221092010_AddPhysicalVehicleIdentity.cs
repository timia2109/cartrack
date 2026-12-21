using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPhysicalVehicleIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PhysicalVehicleId",
                schema: "public",
                table: "Vehicles",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PhysicalVehicles",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhysicalVehicles", x => x.Id);
                });

            // Preserve each personal identity independently, including soft-deleted vehicles and duplicate
            // identification numbers across accounts. Existing foreign keys and version values are untouched.
            migrationBuilder.Sql("""
                INSERT INTO public."PhysicalVehicles" ("Id") SELECT "Id" FROM public."Vehicles";
                UPDATE public."Vehicles" SET "PhysicalVehicleId" = "Id";
                """);
            migrationBuilder.AlterColumn<Guid>(
                name: "PhysicalVehicleId", schema: "public", table: "Vehicles", type: "uuid", nullable: false,
                oldClrType: typeof(Guid), oldType: "uuid", oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_PhysicalVehicleId_UserId",
                schema: "public",
                table: "Vehicles",
                columns: new[] { "PhysicalVehicleId", "UserId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Vehicles_PhysicalVehicles_PhysicalVehicleId",
                schema: "public",
                table: "Vehicles",
                column: "PhysicalVehicleId",
                principalSchema: "public",
                principalTable: "PhysicalVehicles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Vehicles_PhysicalVehicles_PhysicalVehicleId",
                schema: "public",
                table: "Vehicles");

            migrationBuilder.DropTable(
                name: "PhysicalVehicles",
                schema: "public");

            migrationBuilder.DropIndex(
                name: "IX_Vehicles_PhysicalVehicleId_UserId",
                schema: "public",
                table: "Vehicles");

            migrationBuilder.DropColumn(
                name: "PhysicalVehicleId",
                schema: "public",
                table: "Vehicles");
        }
    }
}
