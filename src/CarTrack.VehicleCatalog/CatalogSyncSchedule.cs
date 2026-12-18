namespace CarTrack.VehicleCatalog;

public sealed record CatalogSyncScheduleState(DateTimeOffset? NextCheckAt, int ConsecutiveFailures)
{
    public static CatalogSyncScheduleState Initial { get; } = new(null, 0);
}

public sealed class CatalogSyncSchedule(CatalogSyncOptions options, TimeProvider timeProvider)
{
    public bool IsAutomaticCheckDue(CatalogSyncScheduleState state) =>
        options.Enabled && (state.NextCheckAt is null || state.NextCheckAt <= timeProvider.GetUtcNow());

    public CatalogSyncScheduleState AfterSuccess() => new(timeProvider.GetUtcNow() + options.Interval, 0);

    public CatalogSyncScheduleState AfterLockContention(CatalogSyncScheduleState state)
    {
        var retryAt = timeProvider.GetUtcNow() + options.LockRetryDelay;
        return state with { NextCheckAt = state.NextCheckAt is { } next && next > retryAt ? next : retryAt };
    }

    public CatalogSyncScheduleState AfterFailure(CatalogSyncScheduleState state, DateTimeOffset? retryAt = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(state.ConsecutiveFailures);
        var delay = options.RetryDelays.GetValueOrDefault(state.ConsecutiveFailures, options.Interval);
        var next = timeProvider.GetUtcNow() + delay;
        if (retryAt is { } earliest && earliest > next)
            next = earliest.ToUniversalTime();

        return new CatalogSyncScheduleState(next, checked(state.ConsecutiveFailures + 1));
    }
}
