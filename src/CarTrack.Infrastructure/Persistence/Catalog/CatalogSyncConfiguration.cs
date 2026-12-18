using CarTrack.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarTrack.Infrastructure.Persistence.Catalog;

internal static class CatalogSyncConfiguration
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        var state = modelBuilder.Entity<CatalogProviderState>();
        state.ToTable("CatalogProviderStates", table =>
        {
            table.HasCheckConstraint("CK_CatalogProviderStates_Provider", "length(\"Provider\") > 0");
            table.HasCheckConstraint("CK_CatalogProviderStates_Counts", "\"ConsecutiveFailures\" >= 0 AND \"AppliedMissingEvidenceSources\" >= 0");
            table.HasCheckConstraint("CK_CatalogProviderStates_AppliedDigests", """
                ("LastAppliedReleaseId" IS NULL AND "LastAppliedAt" IS NULL AND "AppliedManifestDigest" IS NULL AND "AppliedArchiveDigest" IS NULL)
                OR ("LastAppliedReleaseId" IS NOT NULL AND "LastAppliedAt" IS NOT NULL AND "AppliedManifestDigest" ~ '^[0-9a-f]{64}$'
                    AND "AppliedManifestDigest" IS NOT NULL AND "AppliedArchiveDigest" ~ '^[0-9a-f]{64}$' AND "AppliedArchiveDigest" IS NOT NULL)
                """);
        });
        state.HasKey(row => row.Id);
        state.Property(row => row.Id).ValueGeneratedNever();
        state.HasAlternateKey(row => row.Provider);
        state.Ignore(row => row.RequiresImport);
        state.Property(row => row.AppliedManifestDigest).HasMaxLength(64);
        state.Property(row => row.AppliedArchiveDigest).HasMaxLength(64);
        state.OwnsOne(row => row.LastSeen, owned => ConfigureRelease(owned, "LastSeen"));
        state.OwnsOne(row => row.LastApplied, owned => ConfigureRelease(owned, "LastApplied"));

        var runs = modelBuilder.Entity<CatalogSyncRun>();
        runs.ToTable("CatalogSyncRuns", table =>
        {
            table.HasCheckConstraint("CK_CatalogSyncRuns_Lifecycle", """
                ("Status" = 'Running' AND "CompletedAt" IS NULL)
                OR ("Status" <> 'Running' AND "CompletedAt" IS NOT NULL AND "CompletedAt" >= "StartedAt")
                """);
            table.HasCheckConstraint("CK_CatalogSyncRuns_Status", "\"Status\" IN ('Running', 'Applied', 'Unchanged', 'Failed', 'Cancelled', 'SkippedBusy', 'Interrupted')");
            table.HasCheckConstraint("CK_CatalogSyncRuns_Trigger", "\"Trigger\" IN ('Scheduled', 'Manual')");
            table.HasCheckConstraint("CK_CatalogSyncRuns_Counts", """
                "Inserted" >= 0 AND "Updated" >= 0 AND "Retired" >= 0 AND "Reactivated" >= 0
                AND "Unchanged" >= 0 AND "MissingEvidenceSources" >= 0
                """);
        });
        runs.HasKey(row => row.Id);
        runs.Property(row => row.Id).ValueGeneratedNever();
        runs.Property(row => row.Status).HasConversion<string>().HasMaxLength(20);
        runs.Property(row => row.Trigger).HasConversion<string>().HasMaxLength(16);
        runs.Property(row => row.FailureCategory).HasConversion<string>().HasMaxLength(32);
        runs.HasOne<CatalogProviderState>().WithMany().HasForeignKey(row => row.Provider).HasPrincipalKey(row => row.Provider)
            .OnDelete(DeleteBehavior.Restrict);
        runs.HasIndex(row => new { row.Provider, row.StartedAt, row.Id });
        runs.HasIndex(row => new { row.Provider, row.Status });
    }

    private static void ConfigureRelease(OwnedNavigationBuilder<CatalogProviderState, CatalogReleaseMetadata> owned, string prefix)
    {
        owned.Property(row => row.ReleaseId).HasColumnName(prefix + "ReleaseId");
        owned.Property(row => row.Tag).HasColumnName(prefix + "Tag");
        owned.Property(row => row.ManifestAssetId).HasColumnName(prefix + "ManifestAssetId");
        owned.Property(row => row.ManifestSize).HasColumnName(prefix + "ManifestSize");
        owned.Property(row => row.ManifestSha256).HasColumnName(prefix + "ManifestSha256").HasMaxLength(64);
        owned.Property(row => row.ArchiveAssetId).HasColumnName(prefix + "ArchiveAssetId");
        owned.Property(row => row.ArchiveSize).HasColumnName(prefix + "ArchiveSize");
        owned.Property(row => row.ArchiveSha256).HasColumnName(prefix + "ArchiveSha256").HasMaxLength(64);
    }
}
