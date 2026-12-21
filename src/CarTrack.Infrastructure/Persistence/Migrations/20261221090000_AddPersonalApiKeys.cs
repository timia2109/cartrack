using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations;

public partial class AddPersonalApiKeys : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PersonalApiKeys", schema: "public",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                SecretHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PersonalApiKeys", key => key.Id);
                table.CheckConstraint("CK_PersonalApiKeys_Name", "length(trim(\"Name\")) > 0");
                table.CheckConstraint("CK_PersonalApiKeys_Expiry", "\"ExpiresAt\" IS NULL OR \"ExpiresAt\" > \"CreatedAt\"");
                table.ForeignKey("FK_PersonalApiKeys_Users_UserId", key => key.UserId, "Users", "Id", principalSchema: "public", onDelete: ReferentialAction.Cascade);
            });
        migrationBuilder.CreateIndex("IX_PersonalApiKeys_UserId", "PersonalApiKeys", "UserId", schema: "public");
        migrationBuilder.CreateIndex("IX_PersonalApiKeys_SecretHash", "PersonalApiKeys", "SecretHash", schema: "public", unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable("PersonalApiKeys", "public");
}
