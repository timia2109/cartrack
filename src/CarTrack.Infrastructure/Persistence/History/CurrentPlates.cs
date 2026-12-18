using CarTrack.Application.History;
using CarTrack.Domain.History;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.History;

internal static class CurrentPlates
{
    public static async Task<IReadOnlyDictionary<Guid, CurrentPlateSummary>> ReadAsync(CarTrackDbContext db, Guid userId,
        Guid[] vehicleIds, DateOnly today, CancellationToken cancellationToken)
    {
        if (vehicleIds.Length == 0)
            return new Dictionary<Guid, CurrentPlateSummary>();
        var rows = await (from assignment in db.PlateAssignments.AsNoTracking()
            join plate in db.LicensePlates.AsNoTracking() on assignment.LicensePlateId equals plate.Id
            where assignment.UserId == userId && plate.UserId == userId && vehicleIds.Contains(assignment.VehicleId) && assignment.DeletedAt == null
            select new { Assignment = assignment, Plate = plate }).ToArrayAsync(cancellationToken);
        var date = new HistoricalDate(today.Year, today.Month, today.Day);
        var interval = new ConfirmedDateInterval(date, date);
        return rows.Where(row => row.Assignment.IsActiveOn(today)).GroupBy(row => row.Assignment.VehicleId).ToDictionary(group => group.Key, group =>
        {
            var candidate = group.Select(row => new { row.Assignment, row.Plate, Confirmed = row.Assignment.GetInterval().OverlapWith(interval) == DateIntervalOverlap.Definite })
                .OrderByDescending(row => row.Assignment.IsPrimary).ThenByDescending(row => row.Confirmed).ThenBy(row => row.Assignment.Id).First();
            return new CurrentPlateSummary(candidate.Plate.Id, candidate.Plate.CountryCode, candidate.Plate.DisplayValue, candidate.Assignment.IsPrimary, candidate.Confirmed);
        });
    }
}
