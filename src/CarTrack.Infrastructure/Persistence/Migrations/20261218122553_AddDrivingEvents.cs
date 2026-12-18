using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDrivingEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DrivingEvents",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                    DateYear = table.Column<int>(type: "integer", nullable: true),
                    DateMonth = table.Column<int>(type: "integer", nullable: true),
                    DateDay = table.Column<int>(type: "integer", nullable: true),
                    EndDateYear = table.Column<int>(type: "integer", nullable: true),
                    EndDateMonth = table.Column<int>(type: "integer", nullable: true),
                    EndDateDay = table.Column<int>(type: "integer", nullable: true),
                    StartOdometerKm = table.Column<decimal>(type: "numeric", nullable: true),
                    EndOdometerKm = table.Column<decimal>(type: "numeric", nullable: true),
                    ManualDistanceKm = table.Column<decimal>(type: "numeric", nullable: true),
                    UsageType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    OtherUsageDescription = table.Column<string>(type: "text", nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    OverlapConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletionOperationId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DrivingEvents", x => x.Id);
                    table.UniqueConstraint("AK_DrivingEvents_Id_UserId", x => new { x.Id, x.UserId });
                    table.CheckConstraint("CK_DrivingEvents_Date", "CASE\n    WHEN \"DateYear\" IS NULL THEN \"DateMonth\" IS NULL AND \"DateDay\" IS NULL\n    WHEN \"DateYear\" NOT BETWEEN 1 AND 9999 THEN FALSE\n    WHEN \"DateMonth\" IS NULL THEN \"DateDay\" IS NULL\n    WHEN \"DateMonth\" NOT BETWEEN 1 AND 12 THEN FALSE\n    WHEN \"DateDay\" IS NULL THEN TRUE\n    ELSE \"DateDay\" BETWEEN 1 AND EXTRACT(DAY FROM (make_date(\"DateYear\", \"DateMonth\", 1) + INTERVAL '1 month - 1 day'))\nEND");
                    table.CheckConstraint("CK_DrivingEvents_DateOrder", "(CASE WHEN \"EndDateYear\" IS NULL THEN NULL\n    WHEN \"EndDateMonth\" IS NULL THEN make_date(\"EndDateYear\", 12, 31)\n    WHEN \"EndDateDay\" IS NULL THEN (make_date(\"EndDateYear\", \"EndDateMonth\", 1) + INTERVAL '1 month - 1 day')::date\n    ELSE make_date(\"EndDateYear\", \"EndDateMonth\", \"EndDateDay\") END) >= make_date(\"DateYear\", COALESCE(\"DateMonth\", 1), COALESCE(\"DateDay\", 1))");
                    table.CheckConstraint("CK_DrivingEvents_Distances", "\"StartOdometerKm\" >= 0 AND \"EndOdometerKm\" >= 0 AND \"ManualDistanceKm\" >= 0");
                    table.CheckConstraint("CK_DrivingEvents_EndDate", "CASE\n    WHEN \"EndDateYear\" IS NULL THEN \"EndDateMonth\" IS NULL AND \"EndDateDay\" IS NULL\n    WHEN \"EndDateYear\" NOT BETWEEN 1 AND 9999 THEN FALSE\n    WHEN \"EndDateMonth\" IS NULL THEN \"EndDateDay\" IS NULL\n    WHEN \"EndDateMonth\" NOT BETWEEN 1 AND 12 THEN FALSE\n    WHEN \"EndDateDay\" IS NULL THEN TRUE\n    ELSE \"EndDateDay\" BETWEEN 1 AND EXTRACT(DAY FROM (make_date(\"EndDateYear\", \"EndDateMonth\", 1) + INTERVAL '1 month - 1 day'))\nEND");
                    table.CheckConstraint("CK_DrivingEvents_EndRequiresStart", "\"EndDateYear\" IS NULL OR \"DateYear\" IS NOT NULL");
                    table.CheckConstraint("CK_DrivingEvents_Lifecycle", "\"CreatedAt\" <= \"UpdatedAt\" AND\n((\"DeletedAt\" IS NULL AND \"DeletionOperationId\" IS NULL) OR\n (\"DeletedAt\" IS NOT NULL AND \"DeletionOperationId\" IS NOT NULL AND \"DeletedAt\" >= \"CreatedAt\" AND \"DeletedAt\" <= \"UpdatedAt\"))");
                    table.CheckConstraint("CK_DrivingEvents_ManualDistanceAlternative", "\"ManualDistanceKm\" IS NULL OR \"StartOdometerKm\" IS NULL OR \"EndOdometerKm\" IS NULL OR \"EndOdometerKm\" < \"StartOdometerKm\"");
                    table.CheckConstraint("CK_DrivingEvents_OtherUsage", "\"OtherUsageDescription\" IS NULL OR \"UsageType\" IS NOT DISTINCT FROM 'Other'");
                    table.CheckConstraint("CK_DrivingEvents_UsageType", "\"UsageType\" IN ('OwnVehicle', 'RentalCar', 'CarSharing', 'CompanyCar', 'PoolVehicle', 'PrivateLoan', 'TestDrive', 'WorkshopReplacement', 'DrivingSchool', 'Event', 'Other')");
                    table.ForeignKey(
                        name: "FK_DrivingEvents_Vehicles_VehicleId_UserId",
                        columns: x => new { x.VehicleId, x.UserId },
                        principalSchema: "public",
                        principalTable: "Vehicles",
                        principalColumns: new[] { "Id", "UserId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DrivingEvents_UserId_DeletedAt_DateYear_DateMonth_DateDay",
                schema: "public",
                table: "DrivingEvents",
                columns: new[] { "UserId", "DeletedAt", "DateYear", "DateMonth", "DateDay" });

            migrationBuilder.CreateIndex(
                name: "IX_DrivingEvents_VehicleId_UserId_DeletedAt",
                schema: "public",
                table: "DrivingEvents",
                columns: new[] { "VehicleId", "UserId", "DeletedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DrivingEvents",
                schema: "public");
        }
    }
}
