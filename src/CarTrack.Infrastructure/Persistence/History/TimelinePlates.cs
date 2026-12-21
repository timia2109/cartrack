using CarTrack.Application.History;
using CarTrack.Domain.History;
using CarTrack.Domain.Plates;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.History;

internal static class TimelinePlates
{
    public static async Task<TimelineEntry[]> AttachAsync(CarTrackDbContext db, Guid userId, DateOnly today,
        TimelineEntry[] entries, CancellationToken cancellationToken)
    {
        var drives = entries.Where(entry => entry.IsDrivingEvent).ToArray();
        var driveIds = drives.Select(entry => entry.Id).ToArray();
        var vehicleIds = drives.Select(entry => entry.VehicleId).Distinct().ToArray();
        var observations = await (from observation in db.PlateObservations.AsNoTracking()
            join plate in db.LicensePlates.AsNoTracking() on observation.LicensePlateId equals plate.Id
            where observation.UserId == userId && plate.UserId == userId && driveIds.Contains(observation.DrivingEventId) && observation.DeletedAt == null
            select new { observation.DrivingEventId, Plate = plate }).ToArrayAsync(cancellationToken);
        var observedByDrive = observations.ToLookup(row => row.DrivingEventId, row => row.Plate);
        var assignments = await (from assignment in db.PlateAssignments.AsNoTracking()
            join plate in db.LicensePlates.AsNoTracking() on assignment.LicensePlateId equals plate.Id
            where assignment.UserId == userId && plate.UserId == userId && vehicleIds.Contains(assignment.VehicleId) && assignment.DeletedAt == null
            select new AssignmentPlate(assignment, plate)).ToArrayAsync(cancellationToken);
        var assignedByVehicle = assignments.ToLookup(row => row.Assignment.VehicleId);
        var current = entries.Where(entry => IsCurrentOwnership(entry, today)).Select(entry => entry.VehicleId).Distinct().ToArray();
        var currentPlates = await CurrentPlates.ReadAsync(db, userId, current, today, cancellationToken);

        return entries.Select(entry => entry with
        {
            Plate = entry.IsDrivingEvent
                ? HistoricalPlate(entry, observedByDrive[entry.Id], assignedByVehicle[entry.VehicleId])
                : IsCurrentOwnership(entry, today) ? currentPlates.GetValueOrDefault(entry.VehicleId) : null,
        }).ToArray();
    }

    private static bool IsCurrentOwnership(TimelineEntry entry, DateOnly today) => !entry.IsDrivingEvent &&
        entry.OwnershipStatus == nameof(OwnershipStatus.Current) &&
        (entry.StartYear is null || new HistoricalDate(entry.StartYear.Value, entry.StartMonth, entry.StartDay).Earliest <= today) &&
        (entry.EndYear is null || new HistoricalDate(entry.EndYear.Value, entry.EndMonth, entry.EndDay).Latest >= today);

    private static CurrentPlateSummary? HistoricalPlate(TimelineEntry entry, IEnumerable<LicensePlate> observations,
        IEnumerable<AssignmentPlate> assignments)
    {
        var observed = observations.ToArray();
        if (observed.Length > 0)
            return observed.Length == 1 ? Summary(observed[0], false) : null;
        if (entry.StartYear is not { } year)
            return null;

        var start = new HistoricalDate(year, entry.StartMonth, entry.StartDay);
        var end = entry.EndYear is { } endYear ? new HistoricalDate(endYear, entry.EndMonth, entry.EndDay) : start;
        var earliest = start.Earliest;
        var latest = end.Latest;
        var candidates = assignments.Where(row => row.Assignment.ValidFrom.Earliest <= latest &&
            (row.Assignment.ValidUntil is null || row.Assignment.ValidUntil.Latest >= earliest)).ToArray();
        if (candidates.Any(row => row.Assignment.IsPrimary))
            candidates = candidates.Where(row => row.Assignment.IsPrimary).ToArray();
        // A plate spanning all plausible event dates can be displayed. An assignment which only overlaps part
        // of a multi-day or imprecisely dated event is insufficient evidence, even if it is marked primary.
        if (candidates.Select(row => row.Plate.Id).Distinct().Count() != 1)
            return null;
        var confirmed = candidates.FirstOrDefault(row => row.Assignment.ValidFrom.Latest <= earliest &&
            (row.Assignment.ValidUntil is null || row.Assignment.ValidUntil.Earliest >= latest));
        return confirmed is null ? null : Summary(confirmed.Plate, confirmed.Assignment.IsPrimary);
    }

    private static CurrentPlateSummary Summary(LicensePlate plate, bool primary) =>
        new(plate.Id, plate.CountryCode, plate.DisplayValue, primary, false);

    private sealed record AssignmentPlate(PlateAssignment Assignment, LicensePlate Plate);
}
