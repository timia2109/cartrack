using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations;

public partial class AddSharedImageRecycle : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>("DeletedAt", "VehicleImages", "timestamp with time zone", schema: "public", nullable: true);
        migrationBuilder.AddColumn<Guid>("DeletionOperationId", "VehicleImages", "uuid", schema: "public", nullable: true);
        migrationBuilder.AddCheckConstraint("CK_VehicleImages_Deletion", "VehicleImages",
            "(\"DeletedAt\" IS NULL AND \"DeletionOperationId\" IS NULL) OR (\"DeletedAt\" IS NOT NULL AND \"DeletionOperationId\" IS NOT NULL AND NOT \"IsPrimary\")", schema: "public");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint("CK_VehicleImages_Deletion", "VehicleImages", schema: "public");
        migrationBuilder.DropColumn("DeletedAt", "VehicleImages", schema: "public");
        migrationBuilder.DropColumn("DeletionOperationId", "VehicleImages", schema: "public");
    }
}
