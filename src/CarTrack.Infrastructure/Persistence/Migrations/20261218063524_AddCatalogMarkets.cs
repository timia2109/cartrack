using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogMarkets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CatalogMarketLines",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ExternalMakeId = table.Column<long>(type: "bigint", nullable: false),
                    Line = table.Column<long>(type: "bigint", nullable: false),
                    ModelName = table.Column<string>(type: "text", nullable: false),
                    ManufacturerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogMarketLines", x => x.Id);
                    table.CheckConstraint("CK_CatalogMarketLines_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogMarketLines_Provider", "length(\"Provider\") > 0");
                    table.ForeignKey(
                        name: "FK_CatalogMarketLines_CatalogManufacturers_ManufacturerId_Prov~",
                        columns: x => new { x.ManufacturerId, x.Provider, x.ExternalMakeId },
                        principalSchema: "public",
                        principalTable: "CatalogManufacturers",
                        principalColumns: new[] { "Id", "Provider", "ExternalId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CatalogMarketOffers",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ExternalOfferId = table.Column<string>(type: "text", nullable: false),
                    ExternalMakeId = table.Column<long>(type: "bigint", nullable: false),
                    ManufacturerId = table.Column<Guid>(type: "uuid", nullable: false),
                    YearFrom = table.Column<long>(type: "bigint", nullable: false),
                    YearTo = table.Column<long>(type: "bigint", nullable: false),
                    Markets = table.Column<string>(type: "text", nullable: true),
                    ModelNames = table.Column<string>(type: "text", nullable: true),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogMarketOffers", x => x.Id);
                    table.CheckConstraint("CK_CatalogMarketOffers_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogMarketOffers_Provider", "length(\"Provider\") > 0");
                    table.ForeignKey(
                        name: "FK_CatalogMarketOffers_CatalogManufacturers_ManufacturerId_Pro~",
                        columns: x => new { x.ManufacturerId, x.Provider, x.ExternalMakeId },
                        principalSchema: "public",
                        principalTable: "CatalogManufacturers",
                        principalColumns: new[] { "Id", "Provider", "ExternalId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CatalogModelYearMarkets",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    Year = table.Column<long>(type: "bigint", nullable: false),
                    ExternalModelId = table.Column<long>(type: "bigint", nullable: false),
                    ExternalVehicleTypeId = table.Column<long>(type: "bigint", nullable: false),
                    Market = table.Column<string>(type: "text", nullable: false),
                    ModelYearId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogModelYearMarkets", x => x.Id);
                    table.CheckConstraint("CK_CatalogModelYearMarkets_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogModelYearMarkets_Provider", "length(\"Provider\") > 0");
                    table.ForeignKey(
                        name: "FK_CatalogModelYearMarkets_CatalogModelYears_ModelYearId_Provi~",
                        columns: x => new { x.ModelYearId, x.Provider, x.Year, x.ExternalModelId, x.ExternalVehicleTypeId },
                        principalSchema: "public",
                        principalTable: "CatalogModelYears",
                        principalColumns: new[] { "Id", "Provider", "Year", "ExternalModelId", "ExternalVehicleTypeId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CatalogReviewedMakes",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ExternalMakeId = table.Column<long>(type: "bigint", nullable: false),
                    ManufacturerId = table.Column<Guid>(type: "uuid", nullable: false),
                    YearFrom = table.Column<long>(type: "bigint", nullable: false),
                    YearTo = table.Column<long>(type: "bigint", nullable: false),
                    ReviewedAt = table.Column<string>(type: "text", nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogReviewedMakes", x => x.Id);
                    table.CheckConstraint("CK_CatalogReviewedMakes_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogReviewedMakes_Provider", "length(\"Provider\") > 0");
                    table.ForeignKey(
                        name: "FK_CatalogReviewedMakes_CatalogManufacturers_ManufacturerId_Pr~",
                        columns: x => new { x.ManufacturerId, x.Provider, x.ExternalMakeId },
                        principalSchema: "public",
                        principalTable: "CatalogManufacturers",
                        principalColumns: new[] { "Id", "Provider", "ExternalId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogMarketLines_ManufacturerId_Provider_ExternalMakeId",
                schema: "public",
                table: "CatalogMarketLines",
                columns: new[] { "ManufacturerId", "Provider", "ExternalMakeId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogMarketLines_Provider_ExternalMakeId_Line_ModelName",
                schema: "public",
                table: "CatalogMarketLines",
                columns: new[] { "Provider", "ExternalMakeId", "Line", "ModelName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogMarketOffers_ManufacturerId_Provider_ExternalMakeId",
                schema: "public",
                table: "CatalogMarketOffers",
                columns: new[] { "ManufacturerId", "Provider", "ExternalMakeId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogMarketOffers_Provider_ExternalOfferId",
                schema: "public",
                table: "CatalogMarketOffers",
                columns: new[] { "Provider", "ExternalOfferId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogModelYearMarkets_ModelYearId_Provider_Year_ExternalM~",
                schema: "public",
                table: "CatalogModelYearMarkets",
                columns: new[] { "ModelYearId", "Provider", "Year", "ExternalModelId", "ExternalVehicleTypeId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogModelYearMarkets_Provider_Year_ExternalModelId_Exter~",
                schema: "public",
                table: "CatalogModelYearMarkets",
                columns: new[] { "Provider", "Year", "ExternalModelId", "ExternalVehicleTypeId", "Market" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogReviewedMakes_ManufacturerId_Provider_ExternalMakeId",
                schema: "public",
                table: "CatalogReviewedMakes",
                columns: new[] { "ManufacturerId", "Provider", "ExternalMakeId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogReviewedMakes_Provider_ExternalMakeId",
                schema: "public",
                table: "CatalogReviewedMakes",
                columns: new[] { "Provider", "ExternalMakeId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CatalogMarketLines",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CatalogMarketOffers",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CatalogModelYearMarkets",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CatalogReviewedMakes",
                schema: "public");
        }
    }
}
