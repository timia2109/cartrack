using CarTrack.Domain.History;

namespace CarTrack.Application.History;

public sealed record DrivingEventWriteResult(DrivingEvent Event, IReadOnlyList<string> Warnings);

public sealed class DrivingEventService(IDrivingEventStore store, IVehicleHistoryLock historyLock, HistoryCalendar calendar, TimeProvider timeProvider)
{
    public Task<DrivingEventPage?> ReadActiveAsync(Guid userId, Guid vehicleId, int offset, int limit, CancellationToken cancellationToken) =>
        store.ReadActiveAsync(userId, vehicleId, offset, limit, cancellationToken);

    public Task<DrivingEvent?> FindActiveAsync(Guid userId, Guid vehicleId, Guid eventId, CancellationToken cancellationToken) =>
        store.FindActiveAsync(userId, vehicleId, eventId, cancellationToken);

    public async Task<DrivingEventWriteResult?> CreateAsync(Guid userId, Guid vehicleId, DrivingEventProfile profile,
        bool confirmManualReplacement, bool confirmOverlap, CancellationToken cancellationToken)
    {
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null)
            return null;
        var result = await CreateWithinTransactionAsync(userId, vehicleId, profile, confirmManualReplacement, confirmOverlap, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    internal async Task<DrivingEventWriteResult> CreateWithinTransactionAsync(Guid userId, Guid vehicleId, DrivingEventProfile profile,
        bool confirmManualReplacement, bool confirmOverlap, CancellationToken cancellationToken)
    {
        ValidateDates(profile);
        var overlapping = await CheckOverlapAsync(userId, vehicleId, profile, null, confirmOverlap, cancellationToken);
        var entry = DrivingEvent.Create(userId, vehicleId, profile, timeProvider.GetUtcNow(), confirmManualReplacement, overlapping);
        store.Add(entry);
        await store.SaveAsync(cancellationToken);
        return Result(entry);
    }

    public async Task<DrivingEventWriteResult?> UpdateAsync(Guid userId, Guid vehicleId, Guid eventId, Guid version,
        DrivingEventProfile profile, bool confirmManualReplacement, bool confirmOverlap, CancellationToken cancellationToken)
    {
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null)
            return null;
        var entry = await store.FindActiveAsync(userId, vehicleId, eventId, cancellationToken);
        if (entry is null)
            return null;
        if (entry.Version != version)
            throw new HistoryVersionConflictException();
        ValidateDates(profile);
        var overlapping = await CheckOverlapAsync(userId, vehicleId, profile, entry, confirmOverlap, cancellationToken);
        entry.Change(profile, timeProvider.GetUtcNow(), confirmManualReplacement, overlapping);
        await store.SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result(entry);
    }

    private void ValidateDates(DrivingEventProfile profile)
    {
        if (profile.Date is { } start && calendar.IsDefinitelyFuture(start) ||
            profile.EndDate is { } end && calendar.IsDefinitelyFuture(end))
            throw new HistoryValidationException("future_driving_date");
    }

    private async Task<bool> CheckOverlapAsync(Guid userId, Guid vehicleId, DrivingEventProfile profile, DrivingEvent? existing,
        bool confirmOverlap, CancellationToken cancellationToken)
    {
        if (profile.Date is not { } start)
            return false;
        var interval = new ConfirmedDateInterval(start, profile.EndDate ?? start);
        var others = await store.ReadOtherDatedEventsAsync(userId, vehicleId, existing?.Id, cancellationToken);
        var conflicts = others.Where(entry => entry.GetDateInterval() is { } other && interval.OverlapWith(other) != DateIntervalOverlap.None)
            .Select(entry => entry.Id).ToArray();
        if (conflicts.Length == 0)
            return false;
        var previouslyConfirmed = existing is { OverlapConfirmed: true } && existing.Date == profile.Date && existing.EndDate == profile.EndDate;
        if (!confirmOverlap && !previouslyConfirmed)
            throw new DrivingOverlapConfirmationRequiredException(conflicts);
        return true;
    }

    public static DrivingEventWriteResult Result(DrivingEvent entry)
    {
        var warnings = new List<string>();
        if (entry.Distance.HasReversedReadings)
            warnings.Add("reversed_odometer");
        if (entry.OverlapConfirmed)
            warnings.Add("overlapping_driving_events");
        return new DrivingEventWriteResult(entry, warnings);
    }
}
