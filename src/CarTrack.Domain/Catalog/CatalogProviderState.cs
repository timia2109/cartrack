namespace CarTrack.Domain.Catalog;

public sealed record CatalogReleaseMetadata(long ReleaseId, string Tag, long ManifestAssetId, long ManifestSize, string? ManifestSha256,
    long ArchiveAssetId, long ArchiveSize, string? ArchiveSha256);

public sealed class CatalogProviderState
{
    public CatalogProviderState(string provider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        Provider = provider;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public string Provider { get; private set; }
    public string? ETag { get; private set; }
    public CatalogReleaseMetadata? LastSeen { get; private set; }
    public CatalogReleaseMetadata? LastApplied { get; private set; }
    public string? AppliedManifestDigest { get; private set; }
    public string? AppliedArchiveDigest { get; private set; }
    public DateTimeOffset? LastCheckedAt { get; private set; }
    public DateTimeOffset? LastSuccessfulCheckAt { get; private set; }
    public DateTimeOffset? LastAppliedAt { get; private set; }
    public DateTimeOffset? NextCheckAt { get; private set; }
    public int ConsecutiveFailures { get; private set; }
    public long AppliedMissingEvidenceSources { get; private set; }

    public bool RequiresImport => LastSeen is not null && LastSeen != LastApplied;

    public void Observe(CatalogReleaseMetadata? release, string? etag, DateTimeOffset checkedAt)
    {
        if (release is not null)
        {
            ValidateRelease(release);
            LastSeen = release with { };
        }
        else if (LastSeen is null)
        {
            throw new InvalidDataException("Unchanged catalog metadata has no previously observed release.");
        }

        ETag = etag;
        LastCheckedAt = checkedAt.ToUniversalTime();
    }

    public void MarkApplied(CatalogReleaseMetadata release, string manifestDigest, string archiveDigest,
        long missingEvidenceSources, DateTimeOffset appliedAt)
    {
        if (LastSeen != release)
            throw new InvalidOperationException("Only the currently observed catalog release can be marked applied.");
        ArgumentOutOfRangeException.ThrowIfNegative(missingEvidenceSources);
        var verifiedManifest = VerifyDigest(manifestDigest, release.ManifestSha256);
        var verifiedArchive = VerifyDigest(archiveDigest, release.ArchiveSha256);

        // The two EF-owned values represent different observations, even when their contents agree.
        LastApplied = release with { };
        AppliedManifestDigest = verifiedManifest;
        AppliedArchiveDigest = verifiedArchive;
        AppliedMissingEvidenceSources = missingEvidenceSources;
        LastAppliedAt = appliedAt.ToUniversalTime();
    }

    public void MarkSuccessfulCheck(DateTimeOffset completedAt, DateTimeOffset nextCheckAt)
    {
        if (LastSeen is null || RequiresImport)
            throw new InvalidOperationException("A successful check requires an applied catalog release.");
        LastSuccessfulCheckAt = completedAt.ToUniversalTime();
        SetSchedule(nextCheckAt, 0);
    }

    public void SetSchedule(DateTimeOffset nextCheckAt, int consecutiveFailures)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(consecutiveFailures);
        NextCheckAt = nextCheckAt.ToUniversalTime();
        ConsecutiveFailures = consecutiveFailures;
    }

    private static void ValidateRelease(CatalogReleaseMetadata release)
    {
        if (release.ReleaseId <= 0 || release.ManifestAssetId <= 0 || release.ArchiveAssetId <= 0 ||
            release.ManifestSize <= 0 || release.ArchiveSize <= 0 || string.IsNullOrWhiteSpace(release.Tag) ||
            release.ManifestSha256 is not null && !IsDigest(release.ManifestSha256) ||
            release.ArchiveSha256 is not null && !IsDigest(release.ArchiveSha256))
            throw new InvalidDataException("Invalid catalog release metadata.");
    }

    private static string VerifyDigest(string digest, string? expected)
    {
        if (!IsDigest(digest) || expected is not null && !digest.Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Verified catalog asset digest does not match the observed release.");
        return digest.ToLowerInvariant();
    }

    private static bool IsDigest(string value) => value.Length == 64 && value.All(Uri.IsHexDigit);
}
