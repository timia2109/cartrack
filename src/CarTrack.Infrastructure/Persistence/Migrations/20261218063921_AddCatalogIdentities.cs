using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogIdentities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CatalogIdentities",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ExternalIdentityId = table.Column<string>(type: "text", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    ExternalMakeId = table.Column<long>(type: "bigint", nullable: false),
                    ManufacturerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExternalVehicleTypeId = table.Column<long>(type: "bigint", nullable: false),
                    VehicleTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    ExternalParentId = table.Column<string>(type: "text", nullable: true),
                    ParentId = table.Column<Guid>(type: "uuid", nullable: true),
                    BodyStyle = table.Column<string>(type: "text", nullable: true),
                    AppearanceRevision = table.Column<string>(type: "text", nullable: true),
                    Names = table.Column<string>(type: "text", nullable: true),
                    Codes = table.Column<string>(type: "text", nullable: true),
                    Specification = table.Column<string>(type: "text", nullable: true),
                    ExteriorDifferences = table.Column<string>(type: "text", nullable: true),
                    Years = table.Column<string>(type: "text", nullable: true),
                    Markets = table.Column<string>(type: "text", nullable: true),
                    YearBasis = table.Column<string>(type: "text", nullable: true),
                    MarketBasis = table.Column<string>(type: "text", nullable: true),
                    EvidenceIds = table.Column<string>(type: "text", nullable: true),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogIdentities", x => x.Id);
                    table.UniqueConstraint("AK_CatalogIdentities_Id_Provider_ExternalIdentityId", x => new { x.Id, x.Provider, x.ExternalIdentityId });
                    table.UniqueConstraint("AK_CatalogIdentities_Id_Provider_ExternalIdentityId_ExternalMa~", x => new { x.Id, x.Provider, x.ExternalIdentityId, x.ExternalMakeId, x.ExternalVehicleTypeId });
                    table.CheckConstraint("CK_CatalogIdentities_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogIdentities_Parent", "(\"ParentId\" IS NULL AND NULLIF(\"ExternalParentId\", '') IS NULL)\nOR (\"ParentId\" IS NOT NULL AND NULLIF(\"ExternalParentId\", '') IS NOT NULL AND \"Id\" <> \"ParentId\")");
                    table.CheckConstraint("CK_CatalogIdentities_Provider", "length(\"Provider\") > 0");
                    table.ForeignKey(
                        name: "FK_CatalogIdentities_CatalogIdentities_ParentId_Provider_Exter~",
                        columns: x => new { x.ParentId, x.Provider, x.ExternalParentId },
                        principalSchema: "public",
                        principalTable: "CatalogIdentities",
                        principalColumns: new[] { "Id", "Provider", "ExternalIdentityId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CatalogIdentities_CatalogManufacturers_ManufacturerId_Provi~",
                        columns: x => new { x.ManufacturerId, x.Provider, x.ExternalMakeId },
                        principalSchema: "public",
                        principalTable: "CatalogManufacturers",
                        principalColumns: new[] { "Id", "Provider", "ExternalId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CatalogIdentities_CatalogVehicleTypes_VehicleTypeId_Provide~",
                        columns: x => new { x.VehicleTypeId, x.Provider, x.ExternalVehicleTypeId },
                        principalSchema: "public",
                        principalTable: "CatalogVehicleTypes",
                        principalColumns: new[] { "Id", "Provider", "ExternalId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CatalogMakeAliases",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ExternalAliasId = table.Column<long>(type: "bigint", nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false),
                    ExternalMakeId = table.Column<long>(type: "bigint", nullable: false),
                    ManufacturerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Years = table.Column<string>(type: "text", nullable: true),
                    Markets = table.Column<string>(type: "text", nullable: true),
                    YearBasis = table.Column<string>(type: "text", nullable: true),
                    MarketBasis = table.Column<string>(type: "text", nullable: true),
                    EvidenceIds = table.Column<string>(type: "text", nullable: true),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogMakeAliases", x => x.Id);
                    table.CheckConstraint("CK_CatalogMakeAliases_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogMakeAliases_Provider", "length(\"Provider\") > 0");
                    table.ForeignKey(
                        name: "FK_CatalogMakeAliases_CatalogManufacturers_ManufacturerId_Prov~",
                        columns: x => new { x.ManufacturerId, x.Provider, x.ExternalMakeId },
                        principalSchema: "public",
                        principalTable: "CatalogManufacturers",
                        principalColumns: new[] { "Id", "Provider", "ExternalId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CatalogIdentityAliases",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ExternalAliasId = table.Column<long>(type: "bigint", nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false),
                    ExternalIdentityId = table.Column<string>(type: "text", nullable: false),
                    IdentityId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    Years = table.Column<string>(type: "text", nullable: true),
                    Markets = table.Column<string>(type: "text", nullable: true),
                    YearBasis = table.Column<string>(type: "text", nullable: true),
                    MarketBasis = table.Column<string>(type: "text", nullable: true),
                    EvidenceIds = table.Column<string>(type: "text", nullable: true),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogIdentityAliases", x => x.Id);
                    table.CheckConstraint("CK_CatalogIdentityAliases_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogIdentityAliases_Provider", "length(\"Provider\") > 0");
                    table.ForeignKey(
                        name: "FK_CatalogIdentityAliases_CatalogIdentities_IdentityId_Provide~",
                        columns: x => new { x.IdentityId, x.Provider, x.ExternalIdentityId },
                        principalSchema: "public",
                        principalTable: "CatalogIdentities",
                        principalColumns: new[] { "Id", "Provider", "ExternalIdentityId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CatalogIdentityLinks",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ExternalIdentityId = table.Column<string>(type: "text", nullable: false),
                    IdentityId = table.Column<Guid>(type: "uuid", nullable: false),
                    Year = table.Column<long>(type: "bigint", nullable: false),
                    ExternalModelId = table.Column<long>(type: "bigint", nullable: false),
                    ExternalVehicleTypeId = table.Column<long>(type: "bigint", nullable: false),
                    ExternalMakeId = table.Column<long>(type: "bigint", nullable: false),
                    ModelYearId = table.Column<Guid>(type: "uuid", nullable: false),
                    Relation = table.Column<string>(type: "text", nullable: false),
                    EvidenceIds = table.Column<string>(type: "text", nullable: true),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogIdentityLinks", x => x.Id);
                    table.CheckConstraint("CK_CatalogIdentityLinks_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogIdentityLinks_Provider", "length(\"Provider\") > 0");
                    table.ForeignKey(
                        name: "FK_CatalogIdentityLinks_CatalogIdentities_IdentityId_Provider_~",
                        columns: x => new { x.IdentityId, x.Provider, x.ExternalIdentityId, x.ExternalMakeId, x.ExternalVehicleTypeId },
                        principalSchema: "public",
                        principalTable: "CatalogIdentities",
                        principalColumns: new[] { "Id", "Provider", "ExternalIdentityId", "ExternalMakeId", "ExternalVehicleTypeId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CatalogIdentityLinks_CatalogModelYears_ModelYearId_Provider~",
                        columns: x => new { x.ModelYearId, x.Provider, x.Year, x.ExternalModelId, x.ExternalVehicleTypeId },
                        principalSchema: "public",
                        principalTable: "CatalogModelYears",
                        principalColumns: new[] { "Id", "Provider", "Year", "ExternalModelId", "ExternalVehicleTypeId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CatalogVisualCompatibility",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ExternalRuleId = table.Column<string>(type: "text", nullable: false),
                    ExternalRequestedIdentityId = table.Column<string>(type: "text", nullable: false),
                    RequestedIdentityId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExternalAssetIdentityId = table.Column<string>(type: "text", nullable: false),
                    AssetIdentityId = table.Column<Guid>(type: "uuid", nullable: false),
                    Decision = table.Column<string>(type: "text", nullable: false),
                    Rationale = table.Column<string>(type: "text", nullable: false),
                    ReviewedBy = table.Column<string>(type: "text", nullable: false),
                    ReviewedAt = table.Column<string>(type: "text", nullable: false),
                    Revision = table.Column<string>(type: "text", nullable: false),
                    Years = table.Column<string>(type: "text", nullable: true),
                    Markets = table.Column<string>(type: "text", nullable: true),
                    YearBasis = table.Column<string>(type: "text", nullable: true),
                    MarketBasis = table.Column<string>(type: "text", nullable: true),
                    EvidenceIds = table.Column<string>(type: "text", nullable: true),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogVisualCompatibility", x => x.Id);
                    table.CheckConstraint("CK_CatalogVisualCompatibility_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogVisualCompatibility_Provider", "length(\"Provider\") > 0");
                    table.ForeignKey(
                        name: "FK_CatalogVisualCompatibility_CatalogIdentities_AssetIdentityI~",
                        columns: x => new { x.AssetIdentityId, x.Provider, x.ExternalAssetIdentityId },
                        principalSchema: "public",
                        principalTable: "CatalogIdentities",
                        principalColumns: new[] { "Id", "Provider", "ExternalIdentityId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CatalogVisualCompatibility_CatalogIdentities_RequestedIdent~",
                        columns: x => new { x.RequestedIdentityId, x.Provider, x.ExternalRequestedIdentityId },
                        principalSchema: "public",
                        principalTable: "CatalogIdentities",
                        principalColumns: new[] { "Id", "Provider", "ExternalIdentityId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogIdentities_ManufacturerId_Provider_ExternalMakeId",
                schema: "public",
                table: "CatalogIdentities",
                columns: new[] { "ManufacturerId", "Provider", "ExternalMakeId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogIdentities_ParentId_Provider_ExternalParentId",
                schema: "public",
                table: "CatalogIdentities",
                columns: new[] { "ParentId", "Provider", "ExternalParentId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogIdentities_Provider_ExternalIdentityId",
                schema: "public",
                table: "CatalogIdentities",
                columns: new[] { "Provider", "ExternalIdentityId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogIdentities_VehicleTypeId_Provider_ExternalVehicleTyp~",
                schema: "public",
                table: "CatalogIdentities",
                columns: new[] { "VehicleTypeId", "Provider", "ExternalVehicleTypeId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogIdentityAliases_IdentityId_Provider_ExternalIdentity~",
                schema: "public",
                table: "CatalogIdentityAliases",
                columns: new[] { "IdentityId", "Provider", "ExternalIdentityId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogIdentityAliases_Provider_ExternalAliasId",
                schema: "public",
                table: "CatalogIdentityAliases",
                columns: new[] { "Provider", "ExternalAliasId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogIdentityAliases_Text",
                schema: "public",
                table: "CatalogIdentityAliases",
                column: "Text");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogIdentityLinks_IdentityId_Provider_ExternalIdentityId~",
                schema: "public",
                table: "CatalogIdentityLinks",
                columns: new[] { "IdentityId", "Provider", "ExternalIdentityId", "ExternalMakeId", "ExternalVehicleTypeId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogIdentityLinks_ModelYearId_Provider_Year_ExternalMode~",
                schema: "public",
                table: "CatalogIdentityLinks",
                columns: new[] { "ModelYearId", "Provider", "Year", "ExternalModelId", "ExternalVehicleTypeId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogIdentityLinks_Provider_ExternalIdentityId_Year_Exter~",
                schema: "public",
                table: "CatalogIdentityLinks",
                columns: new[] { "Provider", "ExternalIdentityId", "Year", "ExternalModelId", "ExternalVehicleTypeId", "Relation" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogMakeAliases_ManufacturerId_Provider_ExternalMakeId",
                schema: "public",
                table: "CatalogMakeAliases",
                columns: new[] { "ManufacturerId", "Provider", "ExternalMakeId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogMakeAliases_Provider_ExternalAliasId",
                schema: "public",
                table: "CatalogMakeAliases",
                columns: new[] { "Provider", "ExternalAliasId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogMakeAliases_Text",
                schema: "public",
                table: "CatalogMakeAliases",
                column: "Text");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogVisualCompatibility_AssetIdentityId_Provider_Externa~",
                schema: "public",
                table: "CatalogVisualCompatibility",
                columns: new[] { "AssetIdentityId", "Provider", "ExternalAssetIdentityId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogVisualCompatibility_Provider_ExternalRuleId",
                schema: "public",
                table: "CatalogVisualCompatibility",
                columns: new[] { "Provider", "ExternalRuleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogVisualCompatibility_RequestedIdentityId_Provider_Ext~",
                schema: "public",
                table: "CatalogVisualCompatibility",
                columns: new[] { "RequestedIdentityId", "Provider", "ExternalRequestedIdentityId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CatalogIdentityAliases",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CatalogIdentityLinks",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CatalogMakeAliases",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CatalogVisualCompatibility",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CatalogIdentities",
                schema: "public");
        }
    }
}
