namespace CarTrack.Domain.Catalog;

public enum CatalogSyncTrigger { Scheduled, Manual }

public enum CatalogSyncRunStatus { Running, Applied, Unchanged, Failed, Cancelled, SkippedBusy, Interrupted }

public enum CatalogSyncFailureCategory
{
    Network, RateLimited, Timeout, InvalidSnapshot, RetirementLimit, IdentityConflict, Database, Unexpected,
}

public sealed record CatalogSyncSummary(long Inserted, long Updated, long Retired, long Reactivated, long Unchanged, long MissingEvidenceSources);

public sealed class CatalogSyncRun
{
    public CatalogSyncRun(string provider, CatalogSyncTrigger trigger, DateTimeOffset startedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        Provider = provider;
        Trigger = trigger;
        StartedAt = startedAt.ToUniversalTime();
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public string Provider { get; private set; }
    public CatalogSyncTrigger Trigger { get; private set; }
    public CatalogSyncRunStatus Status { get; private set; } = CatalogSyncRunStatus.Running;
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public long? ReleaseId { get; private set; }
    public string? ReleaseTag { get; private set; }
    public long Inserted { get; private set; }
    public long Updated { get; private set; }
    public long Retired { get; private set; }
    public long Reactivated { get; private set; }
    public long Unchanged { get; private set; }
    public long MissingEvidenceSources { get; private set; }
    public CatalogSyncFailureCategory? FailureCategory { get; private set; }
    public string? FailureDetails { get; private set; }

    public void ObserveRelease(CatalogReleaseMetadata release)
    {
        EnsureRunning();
        ReleaseId = release.ReleaseId;
        ReleaseTag = release.Tag;
    }

    public void MarkApplied(CatalogSyncSummary summary, DateTimeOffset completedAt)
    {
        EnsureRunning();
        if (ReleaseId is null)
            throw new InvalidOperationException("An applied catalog run requires a release.");
        if (summary.Inserted < 0 || summary.Updated < 0 || summary.Retired < 0 || summary.Reactivated < 0 ||
            summary.Unchanged < 0 || summary.MissingEvidenceSources < 0)
            throw new ArgumentOutOfRangeException(nameof(summary));

        Finish(CatalogSyncRunStatus.Applied, completedAt);
        Inserted = summary.Inserted;
        Updated = summary.Updated;
        Retired = summary.Retired;
        Reactivated = summary.Reactivated;
        Unchanged = summary.Unchanged;
        MissingEvidenceSources = summary.MissingEvidenceSources;
    }

    public void MarkUnchanged(DateTimeOffset completedAt)
    {
        if (ReleaseId is null)
            throw new InvalidOperationException("An unchanged catalog run requires a release.");
        Finish(CatalogSyncRunStatus.Unchanged, completedAt);
    }

    public void MarkFailed(CatalogSyncFailureCategory category, DateTimeOffset completedAt, string? sanitizedDetails = null)
    {
        Finish(CatalogSyncRunStatus.Failed, completedAt);
        FailureCategory = category;
        FailureDetails = sanitizedDetails;
    }

    public void MarkCancelled(DateTimeOffset completedAt) => Finish(CatalogSyncRunStatus.Cancelled, completedAt);
    public void MarkSkippedBusy(DateTimeOffset completedAt) => Finish(CatalogSyncRunStatus.SkippedBusy, completedAt);
    public void MarkInterrupted(DateTimeOffset completedAt) => Finish(CatalogSyncRunStatus.Interrupted, completedAt);

    private void Finish(CatalogSyncRunStatus status, DateTimeOffset completedAt)
    {
        EnsureRunning();
        if (completedAt < StartedAt)
            throw new ArgumentOutOfRangeException(nameof(completedAt));
        Status = status;
        CompletedAt = completedAt.ToUniversalTime();
    }

    private void EnsureRunning()
    {
        if (Status != CatalogSyncRunStatus.Running)
            throw new InvalidOperationException("The catalog import run has already finished.");
    }
}
