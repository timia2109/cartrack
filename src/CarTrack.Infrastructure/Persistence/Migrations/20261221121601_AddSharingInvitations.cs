using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSharingInvitations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "UserName",
                schema: "public",
                table: "Users",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SharingInvitations",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientId = table.Column<Guid>(type: "uuid", nullable: false),
                    VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                    PhysicalVehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                    DrivingEventId = table.Column<Guid>(type: "uuid", nullable: true),
                    DrivingEventVersion = table.Column<Guid>(type: "uuid", nullable: true),
                    RecipientVehicleId = table.Column<Guid>(type: "uuid", nullable: true),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ManufacturerName = table.Column<string>(type: "text", nullable: false),
                    ModelName = table.Column<string>(type: "text", nullable: false),
                    DateYear = table.Column<int>(type: "integer", nullable: true),
                    DateMonth = table.Column<int>(type: "integer", nullable: true),
                    DateDay = table.Column<int>(type: "integer", nullable: true),
                    EndDateYear = table.Column<int>(type: "integer", nullable: true),
                    EndDateMonth = table.Column<int>(type: "integer", nullable: true),
                    EndDateDay = table.Column<int>(type: "integer", nullable: true),
                    DistanceKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                    UsageType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RespondedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SharingInvitations", x => x.Id);
                    table.CheckConstraint("CK_SharingInvitations_Date", "CASE\n    WHEN \"DateYear\" IS NULL THEN \"DateMonth\" IS NULL AND \"DateDay\" IS NULL\n    WHEN \"DateYear\" NOT BETWEEN 1 AND 9999 THEN FALSE\n    WHEN \"DateMonth\" IS NULL THEN \"DateDay\" IS NULL\n    WHEN \"DateMonth\" NOT BETWEEN 1 AND 12 THEN FALSE\n    WHEN \"DateDay\" IS NULL THEN TRUE\n    ELSE \"DateDay\" BETWEEN 1 AND EXTRACT(DAY FROM (make_date(\"DateYear\", \"DateMonth\", 1) + INTERVAL '1 month - 1 day'))\nEND");
                    table.CheckConstraint("CK_SharingInvitations_DifferentUsers", "\"SenderId\" <> \"RecipientId\"");
                    table.CheckConstraint("CK_SharingInvitations_EndDate", "CASE\n    WHEN \"EndDateYear\" IS NULL THEN \"EndDateMonth\" IS NULL AND \"EndDateDay\" IS NULL\n    WHEN \"EndDateYear\" NOT BETWEEN 1 AND 9999 THEN FALSE\n    WHEN \"EndDateMonth\" IS NULL THEN \"EndDateDay\" IS NULL\n    WHEN \"EndDateMonth\" NOT BETWEEN 1 AND 12 THEN FALSE\n    WHEN \"EndDateDay\" IS NULL THEN TRUE\n    ELSE \"EndDateDay\" BETWEEN 1 AND EXTRACT(DAY FROM (make_date(\"EndDateYear\", \"EndDateMonth\", 1) + INTERVAL '1 month - 1 day'))\nEND");
                    table.CheckConstraint("CK_SharingInvitations_Kind", "(\"Kind\" = 'Ownership' AND \"DrivingEventId\" IS NULL AND \"DrivingEventVersion\" IS NULL) OR\n(\"Kind\" = 'Drive' AND \"DrivingEventId\" IS NOT NULL AND \"DrivingEventVersion\" IS NOT NULL)");
                    table.CheckConstraint("CK_SharingInvitations_Status", "(\"Status\" = 'Pending' AND \"RespondedAt\" IS NULL AND \"RecipientVehicleId\" IS NULL) OR\n(\"Status\" IN ('Declined', 'Cancelled') AND \"RespondedAt\" IS NOT NULL AND \"RespondedAt\" >= \"CreatedAt\" AND \"RecipientVehicleId\" IS NULL) OR\n(\"Status\" = 'Accepted' AND \"RespondedAt\" IS NOT NULL AND \"RespondedAt\" >= \"CreatedAt\" AND \"RecipientVehicleId\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_SharingInvitations_Users_RecipientId",
                        column: x => x.RecipientId,
                        principalSchema: "public",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SharingInvitations_Users_SenderId",
                        column: x => x.SenderId,
                        principalSchema: "public",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SharingInvitations_DrivingEventId",
                schema: "public",
                table: "SharingInvitations",
                column: "DrivingEventId",
                unique: true,
                filter: "\"Kind\" = 'Drive' AND \"Status\" = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "IX_SharingInvitations_PhysicalVehicleId_RecipientId",
                schema: "public",
                table: "SharingInvitations",
                columns: new[] { "PhysicalVehicleId", "RecipientId" },
                unique: true,
                filter: "\"Kind\" = 'Ownership' AND \"Status\" = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "IX_SharingInvitations_RecipientId_CreatedAt",
                schema: "public",
                table: "SharingInvitations",
                columns: new[] { "RecipientId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SharingInvitations_SenderId_CreatedAt",
                schema: "public",
                table: "SharingInvitations",
                columns: new[] { "SenderId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SharingInvitations",
                schema: "public");

            migrationBuilder.DropColumn(
                name: "UserName",
                schema: "public",
                table: "Users");
        }
    }
}
