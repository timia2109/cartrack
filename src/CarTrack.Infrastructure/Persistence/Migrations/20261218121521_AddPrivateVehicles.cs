using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPrivateVehicles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_CatalogModelYears_Id_ModelId",
                schema: "public",
                table: "CatalogModelYears",
                columns: new[] { "Id", "ModelId" });

            migrationBuilder.CreateTable(
                name: "Vehicles",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                    ManufacturerName = table.Column<string>(type: "text", nullable: false),
                    ModelName = table.Column<string>(type: "text", nullable: false),
                    CatalogModelId = table.Column<Guid>(type: "uuid", nullable: true),
                    CatalogGenerationId = table.Column<Guid>(type: "uuid", nullable: true),
                    CatalogFaceliftId = table.Column<Guid>(type: "uuid", nullable: true),
                    CatalogModelYearId = table.Column<Guid>(type: "uuid", nullable: true),
                    VehicleType = table.Column<string>(type: "text", nullable: true),
                    GenerationName = table.Column<string>(type: "text", nullable: true),
                    FaceliftName = table.Column<string>(type: "text", nullable: true),
                    SeriesCode = table.Column<string>(type: "text", nullable: true),
                    ModelYear = table.Column<int>(type: "integer", nullable: true),
                    BuildYear = table.Column<int>(type: "integer", nullable: true),
                    FirstRegistrationYear = table.Column<int>(type: "integer", nullable: true),
                    FirstRegistrationMonth = table.Column<int>(type: "integer", nullable: true),
                    FirstRegistrationDay = table.Column<int>(type: "integer", nullable: true),
                    Color = table.Column<string>(type: "text", nullable: true),
                    Trim = table.Column<string>(type: "text", nullable: true),
                    Vin = table.Column<string>(type: "text", nullable: true),
                    Hsn = table.Column<string>(type: "text", nullable: true),
                    Tsn = table.Column<string>(type: "text", nullable: true),
                    Nickname = table.Column<string>(type: "text", nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletionOperationId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vehicles", x => x.Id);
                    table.UniqueConstraint("AK_Vehicles_Id_UserId", x => new { x.Id, x.UserId });
                    table.CheckConstraint("CK_Vehicles_CatalogOptions", "\"CatalogModelId\" IS NOT NULL OR (\"CatalogModelYearId\" IS NULL AND \"CatalogGenerationId\" IS NULL AND \"CatalogFaceliftId\" IS NULL)");
                    table.CheckConstraint("CK_Vehicles_FirstRegistration", "CASE\n    WHEN \"FirstRegistrationYear\" IS NULL THEN \"FirstRegistrationMonth\" IS NULL AND \"FirstRegistrationDay\" IS NULL\n    WHEN \"FirstRegistrationYear\" NOT BETWEEN 1 AND 9999 THEN FALSE\n    WHEN \"FirstRegistrationMonth\" IS NULL THEN \"FirstRegistrationDay\" IS NULL\n    WHEN \"FirstRegistrationMonth\" NOT BETWEEN 1 AND 12 THEN FALSE\n    WHEN \"FirstRegistrationDay\" IS NULL THEN TRUE\n    ELSE \"FirstRegistrationDay\" BETWEEN 1 AND EXTRACT(DAY FROM (make_date(\"FirstRegistrationYear\", \"FirstRegistrationMonth\", 1) + INTERVAL '1 month - 1 day'))\nEND");
                    table.CheckConstraint("CK_Vehicles_Lifecycle", "\"CreatedAt\" <= \"UpdatedAt\" AND\n((\"DeletedAt\" IS NULL AND \"DeletionOperationId\" IS NULL) OR\n (\"DeletedAt\" IS NOT NULL AND \"DeletionOperationId\" IS NOT NULL AND \"DeletedAt\" >= \"CreatedAt\" AND \"DeletedAt\" <= \"UpdatedAt\"))");
                    table.CheckConstraint("CK_Vehicles_Names", "length(btrim(\"ManufacturerName\")) > 0 AND length(btrim(\"ModelName\")) > 0");
                    table.CheckConstraint("CK_Vehicles_Vin", "\"Vin\" IS NULL OR length(\"Vin\") > 0");
                    table.CheckConstraint("CK_Vehicles_Years", "\"ModelYear\" BETWEEN 1 AND 9999 AND \"BuildYear\" BETWEEN 1 AND 9999");
                    table.ForeignKey(
                        name: "FK_Vehicles_CatalogIdentities_CatalogFaceliftId",
                        column: x => x.CatalogFaceliftId,
                        principalSchema: "public",
                        principalTable: "CatalogIdentities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Vehicles_CatalogIdentities_CatalogGenerationId",
                        column: x => x.CatalogGenerationId,
                        principalSchema: "public",
                        principalTable: "CatalogIdentities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Vehicles_CatalogModelYears_CatalogModelYearId_CatalogModelId",
                        columns: x => new { x.CatalogModelYearId, x.CatalogModelId },
                        principalSchema: "public",
                        principalTable: "CatalogModelYears",
                        principalColumns: new[] { "Id", "ModelId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Vehicles_CatalogModels_CatalogModelId",
                        column: x => x.CatalogModelId,
                        principalSchema: "public",
                        principalTable: "CatalogModels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Vehicles_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "public",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_CatalogFaceliftId",
                schema: "public",
                table: "Vehicles",
                column: "CatalogFaceliftId");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_CatalogGenerationId",
                schema: "public",
                table: "Vehicles",
                column: "CatalogGenerationId");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_CatalogModelId",
                schema: "public",
                table: "Vehicles",
                column: "CatalogModelId");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_CatalogModelYearId_CatalogModelId",
                schema: "public",
                table: "Vehicles",
                columns: new[] { "CatalogModelYearId", "CatalogModelId" });

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_UserId_DeletedAt",
                schema: "public",
                table: "Vehicles",
                columns: new[] { "UserId", "DeletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_UserId_Vin",
                schema: "public",
                table: "Vehicles",
                columns: new[] { "UserId", "Vin" },
                unique: true,
                filter: "\"DeletedAt\" IS NULL AND \"Vin\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Vehicles",
                schema: "public");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CatalogModelYears_Id_ModelId",
                schema: "public",
                table: "CatalogModelYears");
        }
    }
}
