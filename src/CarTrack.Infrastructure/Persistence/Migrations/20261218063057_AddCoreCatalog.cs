using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCoreCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CatalogManufacturers",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ExternalId = table.Column<long>(type: "bigint", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogManufacturers", x => x.Id);
                    table.UniqueConstraint("AK_CatalogManufacturers_Id_Provider_ExternalId", x => new { x.Id, x.Provider, x.ExternalId });
                    table.CheckConstraint("CK_CatalogManufacturers_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogManufacturers_Provider", "length(\"Provider\") > 0");
                });

            migrationBuilder.CreateTable(
                name: "CatalogSources",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ExternalId = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Url = table.Column<string>(type: "text", nullable: false),
                    License = table.Column<string>(type: "text", nullable: false),
                    LicenseUrl = table.Column<string>(type: "text", nullable: true),
                    Region = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    RetrievedAt = table.Column<string>(type: "text", nullable: false),
                    YearBasis = table.Column<string>(type: "text", nullable: true),
                    YearFrom = table.Column<long>(type: "bigint", nullable: false),
                    YearTo = table.Column<long>(type: "bigint", nullable: false),
                    Markets = table.Column<string>(type: "text", nullable: true),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogSources", x => x.Id);
                    table.UniqueConstraint("AK_CatalogSources_Id_Provider_ExternalId", x => new { x.Id, x.Provider, x.ExternalId });
                    table.CheckConstraint("CK_CatalogSources_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogSources_Provider", "length(\"Provider\") > 0");
                });

            migrationBuilder.CreateTable(
                name: "CatalogVehicleTypes",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ExternalId = table.Column<long>(type: "bigint", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogVehicleTypes", x => x.Id);
                    table.UniqueConstraint("AK_CatalogVehicleTypes_Id_Provider_ExternalId", x => new { x.Id, x.Provider, x.ExternalId });
                    table.CheckConstraint("CK_CatalogVehicleTypes_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogVehicleTypes_Provider", "length(\"Provider\") > 0");
                });

            migrationBuilder.CreateTable(
                name: "CatalogModels",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ExternalModelId = table.Column<long>(type: "bigint", nullable: false),
                    ExternalVehicleTypeId = table.Column<long>(type: "bigint", nullable: false),
                    ExternalMakeId = table.Column<long>(type: "bigint", nullable: false),
                    ManufacturerId = table.Column<Guid>(type: "uuid", nullable: false),
                    VehicleTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    MakeName = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    FirstYear = table.Column<long>(type: "bigint", nullable: false),
                    LastYear = table.Column<long>(type: "bigint", nullable: false),
                    YearCount = table.Column<long>(type: "bigint", nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogModels", x => x.Id);
                    table.UniqueConstraint("AK_CatalogModels_Id_Provider_ExternalModelId_ExternalVehicleTy~", x => new { x.Id, x.Provider, x.ExternalModelId, x.ExternalVehicleTypeId });
                    table.CheckConstraint("CK_CatalogModels_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogModels_Provider", "length(\"Provider\") > 0");
                    table.ForeignKey(
                        name: "FK_CatalogModels_CatalogManufacturers_ManufacturerId_Provider_~",
                        columns: x => new { x.ManufacturerId, x.Provider, x.ExternalMakeId },
                        principalSchema: "public",
                        principalTable: "CatalogManufacturers",
                        principalColumns: new[] { "Id", "Provider", "ExternalId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CatalogModels_CatalogVehicleTypes_VehicleTypeId_Provider_Ex~",
                        columns: x => new { x.VehicleTypeId, x.Provider, x.ExternalVehicleTypeId },
                        principalSchema: "public",
                        principalTable: "CatalogVehicleTypes",
                        principalColumns: new[] { "Id", "Provider", "ExternalId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CatalogModelYears",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    Year = table.Column<long>(type: "bigint", nullable: false),
                    ExternalModelId = table.Column<long>(type: "bigint", nullable: false),
                    ExternalVehicleTypeId = table.Column<long>(type: "bigint", nullable: false),
                    ExternalMakeId = table.Column<long>(type: "bigint", nullable: false),
                    ModelId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogModelYears", x => x.Id);
                    table.UniqueConstraint("AK_CatalogModelYears_Id_Provider_Year_ExternalModelId_External~", x => new { x.Id, x.Provider, x.Year, x.ExternalModelId, x.ExternalVehicleTypeId });
                    table.CheckConstraint("CK_CatalogModelYears_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogModelYears_Provider", "length(\"Provider\") > 0");
                    table.ForeignKey(
                        name: "FK_CatalogModelYears_CatalogModels_ModelId_Provider_ExternalMo~",
                        columns: x => new { x.ModelId, x.Provider, x.ExternalModelId, x.ExternalVehicleTypeId },
                        principalSchema: "public",
                        principalTable: "CatalogModels",
                        principalColumns: new[] { "Id", "Provider", "ExternalModelId", "ExternalVehicleTypeId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CatalogModelYearSources",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    Year = table.Column<long>(type: "bigint", nullable: false),
                    ExternalModelId = table.Column<long>(type: "bigint", nullable: false),
                    ExternalVehicleTypeId = table.Column<long>(type: "bigint", nullable: false),
                    ExternalSourceId = table.Column<string>(type: "text", nullable: false),
                    ModelYearId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogModelYearSources", x => x.Id);
                    table.CheckConstraint("CK_CatalogModelYearSources_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogModelYearSources_Provider", "length(\"Provider\") > 0");
                    table.ForeignKey(
                        name: "FK_CatalogModelYearSources_CatalogModelYears_ModelYearId_Provi~",
                        columns: x => new { x.ModelYearId, x.Provider, x.Year, x.ExternalModelId, x.ExternalVehicleTypeId },
                        principalSchema: "public",
                        principalTable: "CatalogModelYears",
                        principalColumns: new[] { "Id", "Provider", "Year", "ExternalModelId", "ExternalVehicleTypeId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CatalogModelYearSources_CatalogSources_SourceId_Provider_Ex~",
                        columns: x => new { x.SourceId, x.Provider, x.ExternalSourceId },
                        principalSchema: "public",
                        principalTable: "CatalogSources",
                        principalColumns: new[] { "Id", "Provider", "ExternalId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogManufacturers_Provider_ExternalId",
                schema: "public",
                table: "CatalogManufacturers",
                columns: new[] { "Provider", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogModels_ManufacturerId_Provider_ExternalMakeId",
                schema: "public",
                table: "CatalogModels",
                columns: new[] { "ManufacturerId", "Provider", "ExternalMakeId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogModels_Name",
                schema: "public",
                table: "CatalogModels",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogModels_Provider_ExternalModelId_ExternalVehicleTypeId",
                schema: "public",
                table: "CatalogModels",
                columns: new[] { "Provider", "ExternalModelId", "ExternalVehicleTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogModels_VehicleTypeId_Provider_ExternalVehicleTypeId",
                schema: "public",
                table: "CatalogModels",
                columns: new[] { "VehicleTypeId", "Provider", "ExternalVehicleTypeId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogModelYears_ModelId_Provider_ExternalModelId_External~",
                schema: "public",
                table: "CatalogModelYears",
                columns: new[] { "ModelId", "Provider", "ExternalModelId", "ExternalVehicleTypeId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogModelYears_Provider_Year_ExternalModelId_ExternalVeh~",
                schema: "public",
                table: "CatalogModelYears",
                columns: new[] { "Provider", "Year", "ExternalModelId", "ExternalVehicleTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogModelYearSources_ModelYearId_Provider_Year_ExternalM~",
                schema: "public",
                table: "CatalogModelYearSources",
                columns: new[] { "ModelYearId", "Provider", "Year", "ExternalModelId", "ExternalVehicleTypeId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogModelYearSources_Provider_Year_ExternalModelId_Exter~",
                schema: "public",
                table: "CatalogModelYearSources",
                columns: new[] { "Provider", "Year", "ExternalModelId", "ExternalVehicleTypeId", "ExternalSourceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogModelYearSources_SourceId_Provider_ExternalSourceId",
                schema: "public",
                table: "CatalogModelYearSources",
                columns: new[] { "SourceId", "Provider", "ExternalSourceId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogSources_Provider_ExternalId",
                schema: "public",
                table: "CatalogSources",
                columns: new[] { "Provider", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogVehicleTypes_Provider_ExternalId",
                schema: "public",
                table: "CatalogVehicleTypes",
                columns: new[] { "Provider", "ExternalId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CatalogModelYearSources",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CatalogModelYears",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CatalogSources",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CatalogModels",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CatalogManufacturers",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CatalogVehicleTypes",
                schema: "public");
        }
    }
}
