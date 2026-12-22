using CarTrack.Application.History;
using CarTrack.Domain.Plates;

namespace CarTrack.Application.Plates;

public sealed record PlateAssignmentWriteResult(PlateAssignmentDetail Detail, IReadOnlyList<string> Warnings);

public sealed class PlateService(IPlateStore store, IVehicleHistoryLock historyLock, HistoryCalendar calendar, TimeProvider timeProvider)
{
    public Task<IReadOnlyList<PlateAssignmentDetail>?> ReadAssignmentsAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken) =>
        store.ReadAssignmentsAsync(userId, vehicleId, cancellationToken);

    public Task<IReadOnlyList<PlateObservationDetail>?> ReadObservationsAsync(Guid userId, Guid vehicleId, Guid eventId, CancellationToken cancellationToken) =>
        store.ReadObservationsAsync(userId, vehicleId, eventId, cancellationToken);

    public async Task<PlateAssignmentWriteResult?> WriteAssignmentAsync(Guid userId, Guid vehicleId, Guid? assignmentId, Guid? version,
        PlateSelection selection, PlateAssignmentProfile profile, Guid? confirmFrom, Guid? confirmTo, CancellationToken cancellationToken)
    {
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null)
            return null;
        if (transaction.Vehicle.IsHistoricalSnapshot)
            throw new HistoryValidationException("historical_vehicle_readonly");
        var result = await WriteAssignmentWithinTransactionAsync(userId, vehicleId, assignmentId, version, selection, profile,
            confirmFrom, confirmTo, cancellationToken);
        if (result is not null)
            await transaction.CommitAsync(cancellationToken);
        return result;
    }

    internal async Task<PlateAssignmentWriteResult?> WriteAssignmentWithinTransactionAsync(Guid userId, Guid vehicleId,
        Guid? assignmentId, Guid? version, PlateSelection selection, PlateAssignmentProfile profile, Guid? confirmFrom, Guid? confirmTo,
        CancellationToken cancellationToken)
    {
        var vehicleAssignments = await store.LoadVehicleAssignmentsAsync(userId, vehicleId, cancellationToken);
        if (vehicleAssignments is null)
            return null;
        var assignment = assignmentId is { } id ? vehicleAssignments.SingleOrDefault(row => row.Id == id) : null;
        if (assignmentId.HasValue && assignment is null)
            return null;
        if (assignment is not null && assignment.Version != version)
            throw new HistoryVersionConflictException();
        var plate = await store.ResolveAsync(userId, selection, cancellationToken);
        if (plate is null)
            return null;
        var plateIds = new[] { plate.Id, assignment?.LicensePlateId ?? plate.Id }.Distinct().ToArray();
        if (!await store.LockPlatesAsync(userId, plateIds, cancellationToken))
            return null;
        var related = await store.LoadPlateAssignmentsAsync(userId, plateIds, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var today = calendar.Today;
        assignment ??= PlateAssignment.Create(userId, vehicleId, plate.Id, profile, now);
        var plan = PlateAssignmentRules.Evaluate(assignment, plate.Id, profile, related, today, confirmFrom, confirmTo);
        assignment.Change(profile, now, plan.Transition, plate.Id);
        foreach (var change in plan.OtherChanges)
            change.Assignment.Change(change.Assignment.GetProfile(), now, change.Transition);
        if (assignment.IsPrimary && assignment.IsActiveOn(today))
            foreach (var previous in vehicleAssignments.Where(row => row.Id != assignment.Id && row.IsPrimary && row.IsActiveOn(today)))
                previous.SetPrimary(false, now);
        if (assignmentId is null)
            store.Add(assignment);
        await store.SaveAsync(cancellationToken);
        return new PlateAssignmentWriteResult(new PlateAssignmentDetail(assignment, plate), plan.Warnings);
    }

    public async Task<PlateObservationDetail?> WriteObservationAsync(Guid userId, Guid vehicleId, Guid eventId, Guid? observationId, Guid? version,
        PlateSelection selection, CancellationToken cancellationToken)
    {
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null)
            return null;
        var result = await WriteObservationWithinTransactionAsync(userId, vehicleId, eventId, observationId, version, selection, cancellationToken);
        if (result is not null)
            await transaction.CommitAsync(cancellationToken);
        return result;
    }

    internal async Task<PlateObservationDetail?> WriteObservationWithinTransactionAsync(Guid userId, Guid vehicleId, Guid eventId,
        Guid? observationId, Guid? version, PlateSelection selection, CancellationToken cancellationToken)
    {
        if (await store.FindActiveEventAsync(userId, vehicleId, eventId, cancellationToken) is null)
            return null;
        var observations = await store.LoadObservationsAsync(userId, eventId, cancellationToken);
        var observation = observationId is { } id ? observations.SingleOrDefault(row => row.Id == id) : null;
        if (observationId.HasValue && observation is null)
            return null;
        if (observation is not null && observation.Version != version)
            throw new HistoryVersionConflictException();
        var plate = await store.ResolveAsync(userId, selection, cancellationToken);
        if (plate is null)
            return null;
        if (!await store.LockPlatesAsync(userId, [plate.Id, observation?.LicensePlateId ?? plate.Id], cancellationToken))
            return null;
        if (observations.Any(row => row.Id != observationId && row.LicensePlateId == plate.Id))
            throw new DuplicatePlateObservationException();
        var now = timeProvider.GetUtcNow();
        if (observation is null)
        {
            observation = PlateObservation.Create(userId, eventId, plate.Id, now);
            store.Add(observation);
        }
        else
        {
            observation.ChangePlate(plate.Id, now);
        }
        await store.SaveAsync(cancellationToken);
        return new PlateObservationDetail(observation, plate);
    }
}
