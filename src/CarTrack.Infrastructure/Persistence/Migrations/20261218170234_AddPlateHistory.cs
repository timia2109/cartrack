using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlateHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LicensePlates",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CountryCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    DisplayValue = table.Column<string>(type: "text", nullable: false),
                    NormalizedValue = table.Column<string>(type: "text", nullable: false),
                    CanonicalValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LicensePlates", x => x.Id);
                    table.UniqueConstraint("AK_LicensePlates_Id_UserId", x => new { x.Id, x.UserId });
                    table.CheckConstraint("CK_LicensePlates_Country", "\"CountryCode\" ~ '^[A-Z]{2}$'");
                    table.CheckConstraint("CK_LicensePlates_Values", "length(\"DisplayValue\") > 0 AND length(\"NormalizedValue\") > 0 AND length(\"CanonicalValue\") > 0");
                    table.ForeignKey(
                        name: "FK_LicensePlates_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "public",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlateAssignments",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                    LicensePlateId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                    ValidFromYear = table.Column<int>(type: "integer", nullable: false),
                    ValidFromMonth = table.Column<int>(type: "integer", nullable: true),
                    ValidFromDay = table.Column<int>(type: "integer", nullable: true),
                    ValidUntilYear = table.Column<int>(type: "integer", nullable: true),
                    ValidUntilMonth = table.Column<int>(type: "integer", nullable: true),
                    ValidUntilDay = table.Column<int>(type: "integer", nullable: true),
                    IsPrimary = table.Column<bool>(type: "boolean", nullable: false),
                    TransitionFromAssignmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    TransitionOn = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletionOperationId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlateAssignments", x => x.Id);
                    table.UniqueConstraint("AK_PlateAssignments_Id_UserId", x => new { x.Id, x.UserId });
                    table.CheckConstraint("CK_PlateAssignments_DateOrder", "(CASE WHEN \"ValidUntilYear\" IS NULL THEN NULL\n    WHEN \"ValidUntilMonth\" IS NULL THEN make_date(\"ValidUntilYear\", 12, 31)\n    WHEN \"ValidUntilDay\" IS NULL THEN (make_date(\"ValidUntilYear\", \"ValidUntilMonth\", 1) + INTERVAL '1 month - 1 day')::date\n    ELSE make_date(\"ValidUntilYear\", \"ValidUntilMonth\", \"ValidUntilDay\") END) >= make_date(\"ValidFromYear\", COALESCE(\"ValidFromMonth\", 1), COALESCE(\"ValidFromDay\", 1))");
                    table.CheckConstraint("CK_PlateAssignments_From", "CASE\n    WHEN \"ValidFromYear\" IS NULL THEN \"ValidFromMonth\" IS NULL AND \"ValidFromDay\" IS NULL\n    WHEN \"ValidFromYear\" NOT BETWEEN 1 AND 9999 THEN FALSE\n    WHEN \"ValidFromMonth\" IS NULL THEN \"ValidFromDay\" IS NULL\n    WHEN \"ValidFromMonth\" NOT BETWEEN 1 AND 12 THEN FALSE\n    WHEN \"ValidFromDay\" IS NULL THEN TRUE\n    ELSE \"ValidFromDay\" BETWEEN 1 AND EXTRACT(DAY FROM (make_date(\"ValidFromYear\", \"ValidFromMonth\", 1) + INTERVAL '1 month - 1 day'))\nEND");
                    table.CheckConstraint("CK_PlateAssignments_Lifecycle", "\"CreatedAt\" <= \"UpdatedAt\" AND\n((\"DeletedAt\" IS NULL AND \"DeletionOperationId\" IS NULL) OR\n (\"DeletedAt\" IS NOT NULL AND \"DeletionOperationId\" IS NOT NULL AND \"DeletedAt\" >= \"CreatedAt\" AND \"DeletedAt\" <= \"UpdatedAt\"))");
                    table.CheckConstraint("CK_PlateAssignments_Transition", "(\"TransitionFromAssignmentId\" IS NULL AND \"TransitionOn\" IS NULL) OR\n(\"TransitionFromAssignmentId\" IS NOT NULL AND \"TransitionFromAssignmentId\" <> \"Id\" AND \"TransitionOn\" IS NOT NULL AND\n \"ValidFromMonth\" IS NOT NULL AND \"ValidFromDay\" IS NOT NULL AND\n \"TransitionOn\" = make_date(\"ValidFromYear\", \"ValidFromMonth\", \"ValidFromDay\"))");
                    table.CheckConstraint("CK_PlateAssignments_Until", "CASE\n    WHEN \"ValidUntilYear\" IS NULL THEN \"ValidUntilMonth\" IS NULL AND \"ValidUntilDay\" IS NULL\n    WHEN \"ValidUntilYear\" NOT BETWEEN 1 AND 9999 THEN FALSE\n    WHEN \"ValidUntilMonth\" IS NULL THEN \"ValidUntilDay\" IS NULL\n    WHEN \"ValidUntilMonth\" NOT BETWEEN 1 AND 12 THEN FALSE\n    WHEN \"ValidUntilDay\" IS NULL THEN TRUE\n    ELSE \"ValidUntilDay\" BETWEEN 1 AND EXTRACT(DAY FROM (make_date(\"ValidUntilYear\", \"ValidUntilMonth\", 1) + INTERVAL '1 month - 1 day'))\nEND");
                    table.ForeignKey(
                        name: "FK_PlateAssignments_LicensePlates_LicensePlateId_UserId",
                        columns: x => new { x.LicensePlateId, x.UserId },
                        principalSchema: "public",
                        principalTable: "LicensePlates",
                        principalColumns: new[] { "Id", "UserId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlateAssignments_PlateAssignments_TransitionFromAssignmentI~",
                        columns: x => new { x.TransitionFromAssignmentId, x.UserId },
                        principalSchema: "public",
                        principalTable: "PlateAssignments",
                        principalColumns: new[] { "Id", "UserId" });
                    table.ForeignKey(
                        name: "FK_PlateAssignments_Vehicles_VehicleId_UserId",
                        columns: x => new { x.VehicleId, x.UserId },
                        principalSchema: "public",
                        principalTable: "Vehicles",
                        principalColumns: new[] { "Id", "UserId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlateObservations",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    DrivingEventId = table.Column<Guid>(type: "uuid", nullable: false),
                    LicensePlateId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletionOperationId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlateObservations", x => x.Id);
                    table.CheckConstraint("CK_PlateObservations_Lifecycle", "\"CreatedAt\" <= \"UpdatedAt\" AND\n((\"DeletedAt\" IS NULL AND \"DeletionOperationId\" IS NULL) OR\n (\"DeletedAt\" IS NOT NULL AND \"DeletionOperationId\" IS NOT NULL AND \"DeletedAt\" >= \"CreatedAt\" AND \"DeletedAt\" <= \"UpdatedAt\"))");
                    table.ForeignKey(
                        name: "FK_PlateObservations_DrivingEvents_DrivingEventId_UserId",
                        columns: x => new { x.DrivingEventId, x.UserId },
                        principalSchema: "public",
                        principalTable: "DrivingEvents",
                        principalColumns: new[] { "Id", "UserId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PlateObservations_LicensePlates_LicensePlateId_UserId",
                        columns: x => new { x.LicensePlateId, x.UserId },
                        principalSchema: "public",
                        principalTable: "LicensePlates",
                        principalColumns: new[] { "Id", "UserId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LicensePlates_UserId_CountryCode_CanonicalValue",
                schema: "public",
                table: "LicensePlates",
                columns: new[] { "UserId", "CountryCode", "CanonicalValue" },
                unique: true,
                filter: "\"CanonicalValue\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LicensePlates_UserId_CountryCode_NormalizedValue",
                schema: "public",
                table: "LicensePlates",
                columns: new[] { "UserId", "CountryCode", "NormalizedValue" });

            migrationBuilder.CreateIndex(
                name: "IX_PlateAssignments_LicensePlateId_UserId",
                schema: "public",
                table: "PlateAssignments",
                columns: new[] { "LicensePlateId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlateAssignments_TransitionFromAssignmentId_UserId",
                schema: "public",
                table: "PlateAssignments",
                columns: new[] { "TransitionFromAssignmentId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlateAssignments_UserId_LicensePlateId_DeletedAt",
                schema: "public",
                table: "PlateAssignments",
                columns: new[] { "UserId", "LicensePlateId", "DeletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PlateAssignments_UserId_VehicleId_DeletedAt",
                schema: "public",
                table: "PlateAssignments",
                columns: new[] { "UserId", "VehicleId", "DeletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PlateAssignments_VehicleId_UserId",
                schema: "public",
                table: "PlateAssignments",
                columns: new[] { "VehicleId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlateObservations_DrivingEventId_LicensePlateId",
                schema: "public",
                table: "PlateObservations",
                columns: new[] { "DrivingEventId", "LicensePlateId" },
                unique: true,
                filter: "\"DeletedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PlateObservations_DrivingEventId_UserId",
                schema: "public",
                table: "PlateObservations",
                columns: new[] { "DrivingEventId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlateObservations_LicensePlateId_UserId",
                schema: "public",
                table: "PlateObservations",
                columns: new[] { "LicensePlateId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlateObservations_UserId_LicensePlateId_DeletedAt",
                schema: "public",
                table: "PlateObservations",
                columns: new[] { "UserId", "LicensePlateId", "DeletedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlateAssignments",
                schema: "public");

            migrationBuilder.DropTable(
                name: "PlateObservations",
                schema: "public");

            migrationBuilder.DropTable(
                name: "LicensePlates",
                schema: "public");
        }
    }
}
