using CarTrack.Application.History;
using CarTrack.Application.Images;
using CarTrack.Domain.Images;
using CarTrack.Application.Plates;
using CarTrack.Application.Vehicles;
using CarTrack.Domain.History;
using CarTrack.Domain.Plates;

namespace CarTrack.Application.RecycleBin;

public sealed class RecycleRestorationService(IRecycleBinStore store, IVehicleHistoryLock historyLock, IPlateStore plates,
    IVehicleLookupStore lookup, HistoryCalendar calendar, TimeProvider timeProvider, VehicleImageOptions imageOptions)
{
    public async Task<RestoreResult?> RestoreAsync(Guid userId, Guid vehicleId, RecycleKind kind, Guid id, Guid version,
        RestoreRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken, includeDeleted: true);
        if (transaction is null)
            return null;
        var initial = await store.ReadGraphAsync(userId, vehicleId, false, cancellationToken);
        var initialRoot = initial?.Find(kind, id);
        if (initial is null || initialRoot?.Entry.DeletedAt is null)
            return null;
        if (initialRoot.Entry.Version != version)
            throw new RecycleVersionConflictException();
        if (initial.DeletedParent(initialRoot) is { } parent)
            return new RestoreResult(false, [new RestoreConflict(kind, id, "restore_parent_first", parent.Entry.Id, parent.Kind)], []);
        var initialNodes = Group(initial, initialRoot);
        ValidateCorrections(request, initialNodes);
        var correctedPlates = await ResolveCorrectedPlatesAsync(userId, request, cancellationToken);
        if (correctedPlates is null)
            return null;
        var plateIds = initialNodes.Where(node => node.PlateId.HasValue).Select(node => node.PlateId!.Value)
            .Concat(correctedPlates.Values).Distinct().ToArray();
        if (!await plates.LockPlatesAsync(userId, plateIds, cancellationToken))
            throw new RecycleVersionConflictException();
        var graph = await store.ReadGraphAsync(userId, vehicleId, true, cancellationToken);
        var root = graph?.Find(kind, id);
        if (graph is null || root?.Entry.DeletedAt is null || root.Entry.Version != version)
            throw new RecycleVersionConflictException();
        var selected = Group(graph, root);
        var restoredIds = selected.Select(node => node.Entry.Id).ToHashSet();
        var relatedAssignments = await plates.LoadPlateAssignmentsAsync(userId, plateIds, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var conflicts = new List<RestoreConflict>();
        var warnings = new HashSet<string>(StringComparer.Ordinal);
        var originalDrives = graph.Events.ToDictionary(entry => entry.Id, entry => (entry.Date, entry.EndDate, entry.OverlapConfirmed));

        if (kind == RecycleKind.VehicleImage && graph.Images.Count >= imageOptions.MaxImagesPerVehicle)
            return new RestoreResult(false, [new RestoreConflict(kind, id, "image_count_limit", null, null)], []);
        foreach (var node in selected)
            RestoreNode(node, request, correctedPlates, now);
        if (kind == RecycleKind.Vehicle && graph.Vehicle.Vin is { } vin &&
            await lookup.FindByVinAsync(userId, vin, cancellationToken) is { } duplicate)
            conflicts.Add(new RestoreConflict(RecycleKind.Vehicle, vehicleId, "duplicate_vin", duplicate.Id, RecycleKind.Vehicle));

        CheckDriving(graph, restoredIds, request, originalDrives, now, conflicts, warnings);
        CheckOwnership(graph, restoredIds, request, now, conflicts, warnings);
        CheckReadings(graph, restoredIds, conflicts);
        CheckAssignments(graph, restoredIds, request, relatedAssignments, now, conflicts, warnings);
        CheckObservations(graph, restoredIds, conflicts);
        if (conflicts.Count > 0)
            return new RestoreResult(false, conflicts.Distinct().ToArray(), warnings.Order(StringComparer.Ordinal).ToArray());
        await store.SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new RestoreResult(true, [], warnings.Order(StringComparer.Ordinal).ToArray());
    }

    private static IReadOnlyList<RecycleNode> Group(RecycleGraph graph, RecycleNode root) => graph.Tree(root)
        .Where(node => node.Entry.DeletedAt.HasValue && node.Entry.DeletionOperationId == root.Entry.DeletionOperationId).ToArray();

    private static void ValidateCorrections(RestoreRequest request, IReadOnlyList<RecycleNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(request.Driving);
        ArgumentNullException.ThrowIfNull(request.Ownership);
        ArgumentNullException.ThrowIfNull(request.Readings);
        ArgumentNullException.ThrowIfNull(request.Assignments);
        ArgumentNullException.ThrowIfNull(request.Observations);
        if (request.Vin is not null && nodes.All(node => node.Kind != RecycleKind.Vehicle))
            throw new HistoryValidationException("invalid_restore_correction");
        ValidateIds(RecycleKind.DrivingEvent, request.Driving.Select(correction => correction.Id), nodes);
        ValidateIds(RecycleKind.OwnershipPeriod, request.Ownership.Select(correction => correction.Id), nodes);
        ValidateIds(RecycleKind.OdometerReading, request.Readings.Select(correction => correction.Id), nodes);
        ValidateIds(RecycleKind.PlateAssignment, request.Assignments.Select(correction => correction.Id), nodes);
        ValidateIds(RecycleKind.PlateObservation, request.Observations.Select(correction => correction.Id), nodes);
    }

    private static void ValidateIds(RecycleKind kind, IEnumerable<Guid> requested, IReadOnlyList<RecycleNode> nodes)
    {
        var ids = requested.ToArray();
        if (ids.Distinct().Count() != ids.Length || ids.Any(id => nodes.All(node => node.Kind != kind || node.Entry.Id != id)))
            throw new HistoryValidationException("invalid_restore_correction");
    }

    private async Task<Dictionary<Guid, Guid>?> ResolveCorrectedPlatesAsync(Guid userId, RestoreRequest request, CancellationToken cancellationToken)
    {
        var corrected = new Dictionary<Guid, Guid>();
        var selections = request.Assignments.Select(correction => (correction.Id, correction.Plate))
            .Concat(request.Observations.Select(correction => (correction.Id, correction.Plate)))
            .OrderBy(item => item.Plate.ExistingId).ThenBy(item => item.Plate.CountryCode, StringComparer.Ordinal)
            .ThenBy(item => item.Plate.DisplayValue, StringComparer.Ordinal);
        foreach (var selection in selections)
        {
            var plate = await plates.ResolveAsync(userId, selection.Plate, cancellationToken);
            if (plate is null)
                return null;
            corrected.Add(selection.Id, plate.Id);
        }
        return corrected;
    }

    private static void RestoreNode(RecycleNode node, RestoreRequest request, IReadOnlyDictionary<Guid, Guid> correctedPlates,
        DateTimeOffset now)
    {
        switch (node.Entry)
        {
            case CarTrack.Domain.Vehicles.Vehicle vehicle:
                vehicle.Restore(now, request.Vin is { } vin ? vehicle.GetProfile() with { Vin = vin.Vin } : null, request.Vin?.ConfirmHistoricalVin ?? false);
                break;
            case VehicleImage image:
                image.Restore();
                break;
            case DrivingEvent entry:
                var drive = request.Driving.SingleOrDefault(correction => correction.Id == entry.Id);
                entry.Restore(now, drive?.Profile, drive?.ConfirmManualReplacement ?? false, entry.OverlapConfirmed);
                break;
            case OwnershipPeriod period:
                var own = request.Ownership.SingleOrDefault(correction => correction.Id == period.Id);
                var previous = OwnershipRules.ExistingTransition(period);
                period.Restore(now, own?.Profile, own?.Profile.From?.Precision == HistoricalDatePrecision.Day && own.Profile.From.Earliest == previous?.Day ? previous : null);
                break;
            case OdometerReading reading:
                reading.Restore(now, request.Readings.SingleOrDefault(correction => correction.Id == reading.Id)?.Profile);
                break;
            case PlateAssignment assignment:
                var change = request.Assignments.SingleOrDefault(correction => correction.Id == assignment.Id);
                var plateId = correctedPlates.GetValueOrDefault(assignment.Id, assignment.LicensePlateId);
                var transition = assignment.GetTransition();
                assignment.Restore(now, change?.Profile, change?.Profile.ValidFrom.Precision == HistoricalDatePrecision.Day &&
                    change.Profile.ValidFrom.Earliest == transition?.Day && plateId == assignment.LicensePlateId ? transition : null, plateId);
                break;
            case PlateObservation observation:
                observation.Restore(now);
                if (correctedPlates.TryGetValue(observation.Id, out var corrected))
                    observation.ChangePlate(corrected, now);
                break;
            default:
                throw new InvalidOperationException("Unknown recycle bin record.");
        }
    }

    private void CheckDriving(RecycleGraph graph, HashSet<Guid> restoredIds, RestoreRequest request,
        IReadOnlyDictionary<Guid, (HistoricalDate? Date, HistoricalDate? EndDate, bool OverlapConfirmed)> original,
        DateTimeOffset now, List<RestoreConflict> conflicts, HashSet<string> warnings)
    {
        var active = graph.Events.Where(entry => entry.DeletedAt is null).ToArray();
        foreach (var entry in active.Where(entry => restoredIds.Contains(entry.Id)))
        {
            if (entry.Date is { } start && calendar.IsDefinitelyFuture(start) || entry.EndDate is { } end && calendar.IsDefinitelyFuture(end))
                throw new HistoryValidationException("future_driving_date");
            var interval = entry.GetDateInterval();
            var others = active.Where(other => other.Id != entry.Id && interval is not null && other.GetDateInterval() is { } otherInterval &&
                interval.OverlapWith(otherInterval) != DateIntervalOverlap.None).ToArray();
            foreach (var other in others)
            {
                var confirmed = request.Driving.Any(correction => correction.Id == entry.Id && correction.ConfirmOverlap) ||
                    restoredIds.Contains(other.Id) && (request.Driving.Any(correction => correction.Id == other.Id && correction.ConfirmOverlap) ||
                        original[entry.Id].Date == entry.Date && original[entry.Id].EndDate == entry.EndDate &&
                        original[other.Id].Date == other.Date && original[other.Id].EndDate == other.EndDate &&
                        (original[entry.Id].OverlapConfirmed || original[other.Id].OverlapConfirmed));
                if (!confirmed)
                    conflicts.Add(new RestoreConflict(RecycleKind.DrivingEvent, entry.Id, "driving_overlap_confirmation_required", other.Id, RecycleKind.DrivingEvent));
            }
            entry.Change(entry.GetProfile(), now, overlapConfirmed: others.Length > 0);
            if (others.Length > 0)
                warnings.Add("overlapping_driving_events");
            if (entry.Distance.HasReversedReadings)
                warnings.Add("reversed_odometer");
        }
    }

    private void CheckOwnership(RecycleGraph graph, HashSet<Guid> restoredIds, RestoreRequest request, DateTimeOffset now,
        List<RestoreConflict> conflicts, HashSet<string> warnings)
    {
        foreach (var period in graph.Periods.Where(period => restoredIds.Contains(period.Id)).OrderByDescending(period =>
            request.Ownership.Any(correction => correction.Id == period.Id && (correction.ConfirmFrom.HasValue || correction.ConfirmTo.HasValue))))
        {
            var change = request.Ownership.SingleOrDefault(correction => correction.Id == period.Id);
            try
            {
                var plan = OwnershipRules.Evaluate(period, period.GetProfile(), graph.Periods, calendar.Today, change?.ConfirmFrom, change?.ConfirmTo);
                var modifiesExisting = plan.OtherChanges.FirstOrDefault(other => !restoredIds.Contains(other.Period.Id) && other.Profile != other.Period.GetProfile());
                if (modifiesExisting is not null)
                {
                    conflicts.Add(new RestoreConflict(RecycleKind.OwnershipPeriod, period.Id, "ownership_restore_requires_correction", modifiesExisting.Period.Id, RecycleKind.OwnershipPeriod));
                    continue;
                }
                period.Change(plan.Profile, now, plan.Transition);
                foreach (var other in plan.OtherChanges)
                    other.Period.Change(other.Profile, now, other.Transition);
                warnings.UnionWith(plan.Warnings);
            }
            catch (OwnershipConflictException conflict)
            {
                conflicts.Add(new RestoreConflict(RecycleKind.OwnershipPeriod, period.Id, conflict.Code, conflict.ConflictingPeriodId, RecycleKind.OwnershipPeriod));
            }
        }
    }

    private void CheckReadings(RecycleGraph graph, HashSet<Guid> restoredIds, List<RestoreConflict> conflicts)
    {
        foreach (var reading in graph.Readings.Where(reading => restoredIds.Contains(reading.Id)))
        {
            if (reading.Date is { } date && calendar.IsDefinitelyFuture(date))
                throw new HistoryValidationException("future_odometer_date");
            var other = graph.Readings.FirstOrDefault(row => row.Id != reading.Id && row.DeletedAt is null && row.OwnershipPeriodId == reading.OwnershipPeriodId && row.Kind == reading.Kind);
            if (reading.Kind != OdometerReadingKind.Intermediate && other is not null)
                conflicts.Add(new RestoreConflict(RecycleKind.OdometerReading, reading.Id, "duplicate_odometer_endpoint", other.Id, RecycleKind.OdometerReading));
        }
    }

    private void CheckAssignments(RecycleGraph graph, HashSet<Guid> restoredIds, RestoreRequest request, IReadOnlyList<PlateAssignment> related,
        DateTimeOffset now, List<RestoreConflict> conflicts, HashSet<string> warnings)
    {
        var all = related.Concat(graph.Assignments).DistinctBy(row => row.Id).ToArray();
        foreach (var assignment in graph.Assignments.Where(assignment => restoredIds.Contains(assignment.Id)).OrderByDescending(assignment =>
            request.Assignments.Any(correction => correction.Id == assignment.Id && (correction.ConfirmFrom.HasValue || correction.ConfirmTo.HasValue))))
        {
            var change = request.Assignments.SingleOrDefault(correction => correction.Id == assignment.Id);
            try
            {
                var plan = PlateAssignmentRules.Evaluate(assignment, assignment.LicensePlateId, assignment.GetProfile(), all,
                    calendar.Today, change?.ConfirmFrom, change?.ConfirmTo);
                assignment.Change(assignment.GetProfile(), now, plan.Transition);
                foreach (var other in plan.OtherChanges)
                    other.Assignment.Change(other.Assignment.GetProfile(), now, other.Transition);
                warnings.UnionWith(plan.Warnings);
            }
            catch (PlateAssignmentConflictException conflict)
            {
                conflicts.Add(new RestoreConflict(RecycleKind.PlateAssignment, assignment.Id, conflict.Code, conflict.ConflictingAssignmentId, RecycleKind.PlateAssignment));
            }
            if (assignment.IsPrimary && assignment.IsActiveOn(calendar.Today) && graph.Assignments.FirstOrDefault(row => row.Id != assignment.Id &&
                row.DeletedAt is null && row.IsPrimary && row.IsActiveOn(calendar.Today)) is { } otherPrimary)
                conflicts.Add(new RestoreConflict(RecycleKind.PlateAssignment, assignment.Id, "primary_plate_conflict", otherPrimary.Id, RecycleKind.PlateAssignment));
        }
    }

    private static void CheckObservations(RecycleGraph graph, HashSet<Guid> restoredIds, List<RestoreConflict> conflicts)
    {
        foreach (var observation in graph.Observations.Where(observation => restoredIds.Contains(observation.Id)))
        {
            if (graph.Observations.FirstOrDefault(row => row.Id != observation.Id && row.DeletedAt is null && row.DrivingEventId == observation.DrivingEventId &&
                row.LicensePlateId == observation.LicensePlateId) is { } other)
                conflicts.Add(new RestoreConflict(RecycleKind.PlateObservation, observation.Id, "duplicate_plate_observation", other.Id, RecycleKind.PlateObservation));
        }
    }
}
