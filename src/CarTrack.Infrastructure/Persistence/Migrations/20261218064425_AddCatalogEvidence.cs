using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CatalogEvidence",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ExternalEvidenceId = table.Column<string>(type: "text", nullable: false),
                    ExternalSourceId = table.Column<string>(type: "text", nullable: false),
                    SourceId = table.Column<Guid>(type: "uuid", nullable: true),
                    Url = table.Column<string>(type: "text", nullable: false),
                    RetrievedAt = table.Column<string>(type: "text", nullable: false),
                    Note = table.Column<string>(type: "text", nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogEvidence", x => x.Id);
                    table.CheckConstraint("CK_CatalogEvidence_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CatalogEvidence_Provider", "length(\"Provider\") > 0");
                    table.ForeignKey(
                        name: "FK_CatalogEvidence_CatalogSources_SourceId_Provider_ExternalSo~",
                        columns: x => new { x.SourceId, x.Provider, x.ExternalSourceId },
                        principalSchema: "public",
                        principalTable: "CatalogSources",
                        principalColumns: new[] { "Id", "Provider", "ExternalId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogEvidence_Provider_ExternalEvidenceId",
                schema: "public",
                table: "CatalogEvidence",
                columns: new[] { "Provider", "ExternalEvidenceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogEvidence_SourceId_Provider_ExternalSourceId",
                schema: "public",
                table: "CatalogEvidence",
                columns: new[] { "SourceId", "Provider", "ExternalSourceId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CatalogEvidence",
                schema: "public");
        }
    }
}
