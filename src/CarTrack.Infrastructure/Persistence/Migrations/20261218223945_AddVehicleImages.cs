using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVehicleImages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PublicVehicleImageContents",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Webp = table.Column<byte[]>(type: "bytea", nullable: false),
                    ThumbnailWebp = table.Column<byte[]>(type: "bytea", nullable: false),
                    Width = table.Column<int>(type: "integer", nullable: false),
                    Height = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PublicVehicleImageContents", x => x.Id);
                    table.CheckConstraint("CK_PublicVehicleImageContents_Bytes", "octet_length(\"Webp\") > 0 AND octet_length(\"ThumbnailWebp\") > 0 AND \"Width\" > 0 AND \"Height\" > 0");
                    table.CheckConstraint("CK_PublicVehicleImageContents_Hash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
                });

            migrationBuilder.CreateTable(
                name: "VehicleImages",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                    Source = table.Column<string>(type: "text", nullable: false),
                    IsPrimary = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Width = table.Column<int>(type: "integer", nullable: false),
                    Height = table.Column<int>(type: "integer", nullable: false),
                    PrivateWebp = table.Column<byte[]>(type: "bytea", nullable: true),
                    PrivateThumbnailWebp = table.Column<byte[]>(type: "bytea", nullable: true),
                    PublicContentId = table.Column<Guid>(type: "uuid", nullable: true),
                    SourceTitle = table.Column<string>(type: "text", nullable: true),
                    SourceUrl = table.Column<string>(type: "text", nullable: true),
                    Author = table.Column<string>(type: "text", nullable: true),
                    LicenseName = table.Column<string>(type: "text", nullable: true),
                    LicenseUrl = table.Column<string>(type: "text", nullable: true),
                    Credit = table.Column<string>(type: "text", nullable: true),
                    Changes = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VehicleImages", x => x.Id);
                    table.CheckConstraint("CK_VehicleImages_Dimensions", "\"Width\" > 0 AND \"Height\" > 0");
                    table.CheckConstraint("CK_VehicleImages_Source", "(\"Source\" = 'Upload' AND \"PublicContentId\" IS NULL AND \"PrivateWebp\" IS NOT NULL AND \"PrivateThumbnailWebp\" IS NOT NULL\n AND octet_length(\"PrivateWebp\") > 0 AND octet_length(\"PrivateThumbnailWebp\") > 0\n AND \"SourceTitle\" IS NULL AND \"SourceUrl\" IS NULL AND \"Author\" IS NULL AND \"LicenseName\" IS NULL AND \"LicenseUrl\" IS NULL AND \"Credit\" IS NULL AND \"Changes\" IS NULL)\nOR (\"Source\" = 'Wikimedia' AND \"PublicContentId\" IS NOT NULL AND \"PrivateWebp\" IS NULL AND \"PrivateThumbnailWebp\" IS NULL\n AND \"SourceTitle\" IS NOT NULL AND length(btrim(\"SourceTitle\")) > 0 AND \"SourceUrl\" IS NOT NULL AND length(btrim(\"SourceUrl\")) > 0\n AND \"Author\" IS NOT NULL AND length(btrim(\"Author\")) > 0 AND \"LicenseName\" IS NOT NULL AND length(btrim(\"LicenseName\")) > 0\n AND \"LicenseUrl\" IS NOT NULL AND length(btrim(\"LicenseUrl\")) > 0 AND \"Changes\" IS NOT NULL AND length(btrim(\"Changes\")) > 0)");
                    table.ForeignKey(
                        name: "FK_VehicleImages_PublicVehicleImageContents_PublicContentId",
                        column: x => x.PublicContentId,
                        principalSchema: "public",
                        principalTable: "PublicVehicleImageContents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VehicleImages_Vehicles_VehicleId_UserId",
                        columns: x => new { x.VehicleId, x.UserId },
                        principalSchema: "public",
                        principalTable: "Vehicles",
                        principalColumns: new[] { "Id", "UserId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PublicVehicleImageContents_ContentHash",
                schema: "public",
                table: "PublicVehicleImageContents",
                column: "ContentHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VehicleImages_PublicContentId",
                schema: "public",
                table: "VehicleImages",
                column: "PublicContentId");

            migrationBuilder.CreateIndex(
                name: "IX_VehicleImages_VehicleId",
                schema: "public",
                table: "VehicleImages",
                column: "VehicleId",
                unique: true,
                filter: "\"IsPrimary\"");

            migrationBuilder.CreateIndex(
                name: "IX_VehicleImages_VehicleId_UserId",
                schema: "public",
                table: "VehicleImages",
                columns: new[] { "VehicleId", "UserId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VehicleImages",
                schema: "public");

            migrationBuilder.DropTable(
                name: "PublicVehicleImageContents",
                schema: "public");
        }
    }
}
