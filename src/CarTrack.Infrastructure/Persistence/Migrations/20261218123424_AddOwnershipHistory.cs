using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOwnershipHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OwnershipPeriods",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                    FromYear = table.Column<int>(type: "integer", nullable: true),
                    FromMonth = table.Column<int>(type: "integer", nullable: true),
                    FromDay = table.Column<int>(type: "integer", nullable: true),
                    UntilYear = table.Column<int>(type: "integer", nullable: true),
                    UntilMonth = table.Column<int>(type: "integer", nullable: true),
                    UntilDay = table.Column<int>(type: "integer", nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    OtherDescription = table.Column<string>(type: "text", nullable: true),
                    TransitionFromPeriodId = table.Column<Guid>(type: "uuid", nullable: true),
                    TransitionOn = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletionOperationId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OwnershipPeriods", x => x.Id);
                    table.UniqueConstraint("AK_OwnershipPeriods_Id_UserId", x => new { x.Id, x.UserId });
                    table.UniqueConstraint("AK_OwnershipPeriods_Id_UserId_VehicleId", x => new { x.Id, x.UserId, x.VehicleId });
                    table.CheckConstraint("CK_OwnershipPeriods_DateOrder", "(CASE WHEN \"UntilYear\" IS NULL THEN NULL\n    WHEN \"UntilMonth\" IS NULL THEN make_date(\"UntilYear\", 12, 31)\n    WHEN \"UntilDay\" IS NULL THEN (make_date(\"UntilYear\", \"UntilMonth\", 1) + INTERVAL '1 month - 1 day')::date\n    ELSE make_date(\"UntilYear\", \"UntilMonth\", \"UntilDay\") END) >= make_date(\"FromYear\", COALESCE(\"FromMonth\", 1), COALESCE(\"FromDay\", 1))");
                    table.CheckConstraint("CK_OwnershipPeriods_From", "CASE\n    WHEN \"FromYear\" IS NULL THEN \"FromMonth\" IS NULL AND \"FromDay\" IS NULL\n    WHEN \"FromYear\" NOT BETWEEN 1 AND 9999 THEN FALSE\n    WHEN \"FromMonth\" IS NULL THEN \"FromDay\" IS NULL\n    WHEN \"FromMonth\" NOT BETWEEN 1 AND 12 THEN FALSE\n    WHEN \"FromDay\" IS NULL THEN TRUE\n    ELSE \"FromDay\" BETWEEN 1 AND EXTRACT(DAY FROM (make_date(\"FromYear\", \"FromMonth\", 1) + INTERVAL '1 month - 1 day'))\nEND");
                    table.CheckConstraint("CK_OwnershipPeriods_Lifecycle", "\"CreatedAt\" <= \"UpdatedAt\" AND\n((\"DeletedAt\" IS NULL AND \"DeletionOperationId\" IS NULL) OR\n (\"DeletedAt\" IS NOT NULL AND \"DeletionOperationId\" IS NOT NULL AND \"DeletedAt\" >= \"CreatedAt\" AND \"DeletedAt\" <= \"UpdatedAt\"))");
                    table.CheckConstraint("CK_OwnershipPeriods_Other", "\"OtherDescription\" IS NULL OR \"Type\" IS NOT DISTINCT FROM 'Other'");
                    table.CheckConstraint("CK_OwnershipPeriods_Status", "\"Status\" IN ('Current', 'Ended')");
                    table.CheckConstraint("CK_OwnershipPeriods_Transition", "(\"TransitionFromPeriodId\" IS NULL AND \"TransitionOn\" IS NULL) OR\n(\"TransitionFromPeriodId\" IS NOT NULL AND \"TransitionFromPeriodId\" <> \"Id\" AND \"TransitionOn\" IS NOT NULL AND\n \"FromYear\" IS NOT NULL AND \"FromMonth\" IS NOT NULL AND \"FromDay\" IS NOT NULL AND\n \"TransitionOn\" = make_date(\"FromYear\", \"FromMonth\", \"FromDay\"))");
                    table.CheckConstraint("CK_OwnershipPeriods_Type", "\"Type\" IN ('Ownership', 'Financing', 'Leasing', 'CarSubscription', 'CompanyCar', 'LongTermRental', 'FamilyVehicle', 'LongTermLoan', 'Other')");
                    table.CheckConstraint("CK_OwnershipPeriods_Until", "CASE\n    WHEN \"UntilYear\" IS NULL THEN \"UntilMonth\" IS NULL AND \"UntilDay\" IS NULL\n    WHEN \"UntilYear\" NOT BETWEEN 1 AND 9999 THEN FALSE\n    WHEN \"UntilMonth\" IS NULL THEN \"UntilDay\" IS NULL\n    WHEN \"UntilMonth\" NOT BETWEEN 1 AND 12 THEN FALSE\n    WHEN \"UntilDay\" IS NULL THEN TRUE\n    ELSE \"UntilDay\" BETWEEN 1 AND EXTRACT(DAY FROM (make_date(\"UntilYear\", \"UntilMonth\", 1) + INTERVAL '1 month - 1 day'))\nEND");
                    table.ForeignKey(
                        name: "FK_OwnershipPeriods_OwnershipPeriods_TransitionFromPeriodId_Us~",
                        columns: x => new { x.TransitionFromPeriodId, x.UserId, x.VehicleId },
                        principalSchema: "public",
                        principalTable: "OwnershipPeriods",
                        principalColumns: new[] { "Id", "UserId", "VehicleId" });
                    table.ForeignKey(
                        name: "FK_OwnershipPeriods_Vehicles_VehicleId_UserId",
                        columns: x => new { x.VehicleId, x.UserId },
                        principalSchema: "public",
                        principalTable: "Vehicles",
                        principalColumns: new[] { "Id", "UserId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OdometerReadings",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnershipPeriodId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                    Kilometers = table.Column<decimal>(type: "numeric", nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    DateYear = table.Column<int>(type: "integer", nullable: true),
                    DateMonth = table.Column<int>(type: "integer", nullable: true),
                    DateDay = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletionOperationId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OdometerReadings", x => x.Id);
                    table.CheckConstraint("CK_OdometerReadings_Date", "CASE\n    WHEN \"DateYear\" IS NULL THEN \"DateMonth\" IS NULL AND \"DateDay\" IS NULL\n    WHEN \"DateYear\" NOT BETWEEN 1 AND 9999 THEN FALSE\n    WHEN \"DateMonth\" IS NULL THEN \"DateDay\" IS NULL\n    WHEN \"DateMonth\" NOT BETWEEN 1 AND 12 THEN FALSE\n    WHEN \"DateDay\" IS NULL THEN TRUE\n    ELSE \"DateDay\" BETWEEN 1 AND EXTRACT(DAY FROM (make_date(\"DateYear\", \"DateMonth\", 1) + INTERVAL '1 month - 1 day'))\nEND");
                    table.CheckConstraint("CK_OdometerReadings_Kilometers", "\"Kilometers\" >= 0");
                    table.CheckConstraint("CK_OdometerReadings_Kind", "\"Kind\" IN ('Takeover', 'Intermediate', 'Return')");
                    table.CheckConstraint("CK_OdometerReadings_Lifecycle", "\"CreatedAt\" <= \"UpdatedAt\" AND\n((\"DeletedAt\" IS NULL AND \"DeletionOperationId\" IS NULL) OR\n (\"DeletedAt\" IS NOT NULL AND \"DeletionOperationId\" IS NOT NULL AND \"DeletedAt\" >= \"CreatedAt\" AND \"DeletedAt\" <= \"UpdatedAt\"))");
                    table.ForeignKey(
                        name: "FK_OdometerReadings_OwnershipPeriods_OwnershipPeriodId_UserId",
                        columns: x => new { x.OwnershipPeriodId, x.UserId },
                        principalSchema: "public",
                        principalTable: "OwnershipPeriods",
                        principalColumns: new[] { "Id", "UserId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OdometerReadings_OwnershipPeriodId_Kind",
                schema: "public",
                table: "OdometerReadings",
                columns: new[] { "OwnershipPeriodId", "Kind" },
                unique: true,
                filter: "\"DeletedAt\" IS NULL AND \"Kind\" IN ('Takeover', 'Return')");

            migrationBuilder.CreateIndex(
                name: "IX_OdometerReadings_OwnershipPeriodId_UserId_DeletedAt",
                schema: "public",
                table: "OdometerReadings",
                columns: new[] { "OwnershipPeriodId", "UserId", "DeletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipPeriods_TransitionFromPeriodId_UserId_VehicleId",
                schema: "public",
                table: "OwnershipPeriods",
                columns: new[] { "TransitionFromPeriodId", "UserId", "VehicleId" });

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipPeriods_UserId_DeletedAt_FromYear_FromMonth_FromDay",
                schema: "public",
                table: "OwnershipPeriods",
                columns: new[] { "UserId", "DeletedAt", "FromYear", "FromMonth", "FromDay" });

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipPeriods_VehicleId_UserId_DeletedAt",
                schema: "public",
                table: "OwnershipPeriods",
                columns: new[] { "VehicleId", "UserId", "DeletedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OdometerReadings",
                schema: "public");

            migrationBuilder.DropTable(
                name: "OwnershipPeriods",
                schema: "public");
        }
    }
}
