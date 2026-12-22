using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHistoricalDriveSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsHistoricalSnapshot",
                schema: "public",
                table: "Vehicles",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "DriveInvitationSnapshots",
                schema: "public",
                columns: table => new
                {
                    InvitationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SnapshotJson = table.Column<string>(type: "text", nullable: false),
                    PreviewJson = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DriveInvitationSnapshots", x => x.InvitationId);
                    table.ForeignKey(
                        name: "FK_DriveInvitationSnapshots_SharingInvitations_InvitationId",
                        column: x => x.InvitationId,
                        principalSchema: "public",
                        principalTable: "SharingInvitations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SharedDriveLinks",
                schema: "public",
                columns: table => new
                {
                    PhysicalVehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                    DrivingEventId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SharedDriveLinks", x => new { x.PhysicalVehicleId, x.DrivingEventId });
                    table.ForeignKey(
                        name: "FK_SharedDriveLinks_DrivingEvents_DrivingEventId",
                        column: x => x.DrivingEventId,
                        principalSchema: "public",
                        principalTable: "DrivingEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SharedDriveLinks_PhysicalVehicles_PhysicalVehicleId",
                        column: x => x.PhysicalVehicleId,
                        principalSchema: "public",
                        principalTable: "PhysicalVehicles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SharedDriveLinks_DrivingEventId",
                schema: "public",
                table: "SharedDriveLinks",
                column: "DrivingEventId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DriveInvitationSnapshots",
                schema: "public");

            migrationBuilder.DropTable(
                name: "SharedDriveLinks",
                schema: "public");

            migrationBuilder.DropColumn(
                name: "IsHistoricalSnapshot",
                schema: "public",
                table: "Vehicles");
        }
    }
}
