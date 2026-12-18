using CarTrack.Domain.History;

namespace CarTrack.Application.History;

public sealed record OwnershipWriteResult(OwnershipDetails Details, IReadOnlyList<string> Warnings);
public sealed record OdometerWriteResult(OdometerReading Reading, OdometerDistance Mileage);

public sealed class OwnershipService(IOwnershipStore store, IVehicleHistoryLock historyLock, HistoryCalendar calendar, TimeProvider timeProvider)
{
    public Task<OwnershipPage?> ReadActiveAsync(Guid userId, Guid vehicleId, int offset, int limit, CancellationToken cancellationToken) =>
        store.ReadActiveAsync(userId, vehicleId, offset, limit, cancellationToken);

    public Task<OwnershipDetails?> ReadDetailAsync(Guid userId, Guid vehicleId, Guid periodId, CancellationToken cancellationToken) =>
        store.ReadDetailAsync(userId, vehicleId, periodId, cancellationToken);

    public async Task<OwnershipWriteResult?> WritePeriodAsync(Guid userId, Guid vehicleId, Guid? periodId, Guid? version,
        OwnershipProfile profile, Guid? confirmFrom, Guid? confirmTo, CancellationToken cancellationToken)
    {
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null)
            return null;
        var result = await WritePeriodWithinTransactionAsync(userId, vehicleId, periodId, version, profile, confirmFrom, confirmTo, cancellationToken);
        if (result is not null)
            await transaction.CommitAsync(cancellationToken);
        return result;
    }

    internal async Task<OwnershipWriteResult?> WritePeriodWithinTransactionAsync(Guid userId, Guid vehicleId, Guid? periodId,
        Guid? version, OwnershipProfile profile, Guid? confirmFrom, Guid? confirmTo, CancellationToken cancellationToken)
    {
        var periods = await store.LoadActiveAsync(userId, vehicleId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var period = periodId is { } id ? periods.SingleOrDefault(row => row.Id == id) : OwnershipPeriod.Create(userId, vehicleId, profile, now);
        if (period is null)
            return null;
        if (periodId.HasValue && version != period.Version)
            throw new HistoryVersionConflictException();
        var plan = OwnershipRules.Evaluate(period, profile, periods, calendar.Today, confirmFrom, confirmTo);
        period.Change(plan.Profile, now, plan.Transition);
        foreach (var change in plan.OtherChanges)
            change.Period.Change(change.Profile, now, change.Transition);
        if (periodId is null)
            store.Add(period);
        await store.SaveAsync(cancellationToken);
        var readings = await store.LoadReadingsAsync(userId, period.Id, cancellationToken);
        return new OwnershipWriteResult(new OwnershipDetails(period, readings), plan.Warnings);
    }

    public async Task<OdometerWriteResult?> WriteReadingAsync(Guid userId, Guid vehicleId, Guid periodId, Guid? readingId,
        Guid? version, OdometerReadingProfile profile, CancellationToken cancellationToken)
    {
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null)
            return null;
        var period = (await store.LoadActiveAsync(userId, vehicleId, cancellationToken)).SingleOrDefault(row => row.Id == periodId);
        if (period is null)
            return null;
        var readings = await store.LoadReadingsAsync(userId, periodId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var reading = readingId is { } id ? readings.SingleOrDefault(row => row.Id == id) : OdometerReading.Create(userId, periodId, profile, now);
        if (reading is null)
            return null;
        if (readingId.HasValue && version != reading.Version)
            throw new HistoryVersionConflictException();
        if (profile.Date is { } date && calendar.IsDefinitelyFuture(date))
            throw new HistoryValidationException("future_odometer_date");
        if (profile.Kind != OdometerReadingKind.Intermediate && readings.Any(other => other.Id != reading.Id && other.Kind == profile.Kind))
            throw new DuplicateOdometerEndpointException();
        reading.Change(profile, now);
        if (readingId is null)
            store.Add(reading);
        await store.SaveAsync(cancellationToken);
        var result = OwnershipMileage.Calculate(period, readingId is null ? readings.Append(reading) : readings, calendar.Today);
        await transaction.CommitAsync(cancellationToken);
        return new OdometerWriteResult(reading, result);
    }
}
