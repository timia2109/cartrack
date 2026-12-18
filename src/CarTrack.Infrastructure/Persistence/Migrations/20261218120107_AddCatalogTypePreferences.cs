using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogTypePreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UserCatalogVehicleTypePreferences",
                schema: "public",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CatalogVehicleTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserCatalogVehicleTypePreferences", x => new { x.UserId, x.CatalogVehicleTypeId });
                    table.ForeignKey(
                        name: "FK_UserCatalogVehicleTypePreferences_CatalogVehicleTypes_Catal~",
                        column: x => x.CatalogVehicleTypeId,
                        principalSchema: "public",
                        principalTable: "CatalogVehicleTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserCatalogVehicleTypePreferences_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "public",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserCatalogVehicleTypePreferences_CatalogVehicleTypeId",
                schema: "public",
                table: "UserCatalogVehicleTypePreferences",
                column: "CatalogVehicleTypeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserCatalogVehicleTypePreferences",
                schema: "public");
        }
    }
}
