using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogSyncHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CatalogProviderStates",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ETag = table.Column<string>(type: "text", nullable: true),
                    LastSeenReleaseId = table.Column<long>(type: "bigint", nullable: true),
                    LastSeenTag = table.Column<string>(type: "text", nullable: true),
                    LastSeenManifestAssetId = table.Column<long>(type: "bigint", nullable: true),
                    LastSeenManifestSize = table.Column<long>(type: "bigint", nullable: true),
                    LastSeenManifestSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    LastSeenArchiveAssetId = table.Column<long>(type: "bigint", nullable: true),
                    LastSeenArchiveSize = table.Column<long>(type: "bigint", nullable: true),
                    LastSeenArchiveSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    LastAppliedReleaseId = table.Column<long>(type: "bigint", nullable: true),
                    LastAppliedTag = table.Column<string>(type: "text", nullable: true),
                    LastAppliedManifestAssetId = table.Column<long>(type: "bigint", nullable: true),
                    LastAppliedManifestSize = table.Column<long>(type: "bigint", nullable: true),
                    LastAppliedManifestSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    LastAppliedArchiveAssetId = table.Column<long>(type: "bigint", nullable: true),
                    LastAppliedArchiveSize = table.Column<long>(type: "bigint", nullable: true),
                    LastAppliedArchiveSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    AppliedManifestDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    AppliedArchiveDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    LastCheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastSuccessfulCheckAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastAppliedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    NextCheckAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ConsecutiveFailures = table.Column<int>(type: "integer", nullable: false),
                    AppliedMissingEvidenceSources = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogProviderStates", x => x.Id);
                    table.UniqueConstraint("AK_CatalogProviderStates_Provider", x => x.Provider);
                    table.CheckConstraint("CK_CatalogProviderStates_AppliedDigests", "(\"LastAppliedReleaseId\" IS NULL AND \"LastAppliedAt\" IS NULL AND \"AppliedManifestDigest\" IS NULL AND \"AppliedArchiveDigest\" IS NULL)\nOR (\"LastAppliedReleaseId\" IS NOT NULL AND \"LastAppliedAt\" IS NOT NULL AND \"AppliedManifestDigest\" ~ '^[0-9a-f]{64}$'\n    AND \"AppliedManifestDigest\" IS NOT NULL AND \"AppliedArchiveDigest\" ~ '^[0-9a-f]{64}$' AND \"AppliedArchiveDigest\" IS NOT NULL)");
                    table.CheckConstraint("CK_CatalogProviderStates_Counts", "\"ConsecutiveFailures\" >= 0 AND \"AppliedMissingEvidenceSources\" >= 0");
                    table.CheckConstraint("CK_CatalogProviderStates_Provider", "length(\"Provider\") > 0");
                });

            migrationBuilder.CreateTable(
                name: "CatalogSyncRuns",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    Trigger = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReleaseId = table.Column<long>(type: "bigint", nullable: true),
                    ReleaseTag = table.Column<string>(type: "text", nullable: true),
                    Inserted = table.Column<long>(type: "bigint", nullable: false),
                    Updated = table.Column<long>(type: "bigint", nullable: false),
                    Retired = table.Column<long>(type: "bigint", nullable: false),
                    Reactivated = table.Column<long>(type: "bigint", nullable: false),
                    Unchanged = table.Column<long>(type: "bigint", nullable: false),
                    MissingEvidenceSources = table.Column<long>(type: "bigint", nullable: false),
                    FailureCategory = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    FailureDetails = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogSyncRuns", x => x.Id);
                    table.CheckConstraint("CK_CatalogSyncRuns_Counts", "\"Inserted\" >= 0 AND \"Updated\" >= 0 AND \"Retired\" >= 0 AND \"Reactivated\" >= 0\nAND \"Unchanged\" >= 0 AND \"MissingEvidenceSources\" >= 0");
                    table.CheckConstraint("CK_CatalogSyncRuns_Lifecycle", "(\"Status\" = 'Running' AND \"CompletedAt\" IS NULL)\nOR (\"Status\" <> 'Running' AND \"CompletedAt\" IS NOT NULL AND \"CompletedAt\" >= \"StartedAt\")");
                    table.CheckConstraint("CK_CatalogSyncRuns_Status", "\"Status\" IN ('Running', 'Applied', 'Unchanged', 'Failed', 'Cancelled', 'SkippedBusy', 'Interrupted')");
                    table.CheckConstraint("CK_CatalogSyncRuns_Trigger", "\"Trigger\" IN ('Scheduled', 'Manual')");
                    table.ForeignKey(
                        name: "FK_CatalogSyncRuns_CatalogProviderStates_Provider",
                        column: x => x.Provider,
                        principalSchema: "public",
                        principalTable: "CatalogProviderStates",
                        principalColumn: "Provider",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogSyncRuns_Provider_StartedAt_Id",
                schema: "public",
                table: "CatalogSyncRuns",
                columns: new[] { "Provider", "StartedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogSyncRuns_Provider_Status",
                schema: "public",
                table: "CatalogSyncRuns",
                columns: new[] { "Provider", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CatalogSyncRuns",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CatalogProviderStates",
                schema: "public");
        }
    }
}
