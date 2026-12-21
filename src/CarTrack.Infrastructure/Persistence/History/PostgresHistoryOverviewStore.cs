using System.Data;
using CarTrack.Application.History;
using CarTrack.Domain.History;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.History;

internal sealed class PostgresHistoryOverviewStore(CarTrackDbContext db) : IHistoryOverviewStore
{
    public async Task<GaragePage> ReadGarageAsync(Guid userId, DateOnly today, bool? current, OwnershipType? type,
        int offset, int limit, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var vehicles = db.Vehicles.AsNoTracking().Where(vehicle => vehicle.UserId == userId && vehicle.DeletedAt == null);
        var periods = await (from vehicle in vehicles
            join period in db.OwnershipPeriods.AsNoTracking() on vehicle.Id equals period.VehicleId
            where period.UserId == userId && period.DeletedAt == null
            select period).ToArrayAsync(cancellationToken);
        var groups = periods.GroupBy(period => period.VehicleId).Select(group =>
        {
            var active = group.SingleOrDefault(period => period.IsCurrentOn(today));
            return new { VehicleId = group.Key, Active = active, Periods = group.ToArray() };
        }).Where(group => (current is null || current == (group.Active is not null)) &&
            (type is null || (group.Active is { } active ? active.Type == type : group.Periods.Any(period => period.Type == type))))
            .ToDictionary(group => group.VehicleId);
        var ids = groups.Keys.ToArray();
        var page = await vehicles.Where(vehicle => ids.Contains(vehicle.Id)).OrderBy(vehicle => vehicle.ManufacturerName)
            .ThenBy(vehicle => vehicle.ModelName).ThenBy(vehicle => vehicle.Id).Skip(offset).Take(limit).ToArrayAsync(cancellationToken);
        var plates = await CurrentPlates.ReadAsync(db, userId, page.Select(vehicle => vehicle.Id).ToArray(), today, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new GaragePage(page.Select(vehicle => new GarageVehicle(vehicle, groups[vehicle.Id].Periods
            .OrderByDescending(period => period.IsCurrentOn(today)).ThenByDescending(period => period.From?.Earliest)
            .ThenByDescending(period => period.Id).ToArray(), plates.GetValueOrDefault(vehicle.Id))).ToArray(), groups.Count);
    }

    public async Task<TimelinePage> ReadTimelineAsync(Guid userId, DateOnly today, DrivingUsageType? usageType, bool? dated, int offset, int limit,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var vehicles = db.Vehicles.AsNoTracking().Where(vehicle => vehicle.UserId == userId && vehicle.DeletedAt == null);
        var events = from vehicle in vehicles
            join entry in db.DrivingEvents.AsNoTracking() on vehicle.Id equals entry.VehicleId
            where entry.UserId == userId && entry.DeletedAt == null && (usageType == null || entry.UsageType == usageType)
            select new TimelineEntry
            {
                Id = entry.Id, VehicleId = vehicle.Id, ManufacturerName = vehicle.ManufacturerName, ModelName = vehicle.ModelName,
                Nickname = vehicle.Nickname, IsDrivingEvent = true,
                StartYear = entry.DateYear, StartMonth = entry.DateMonth, StartDay = entry.DateDay,
                EndYear = entry.EndDateYear, EndMonth = entry.EndDateMonth, EndDay = entry.EndDateDay,
                AnchorYear = entry.DateYear, AnchorMonth = entry.DateMonth, AnchorDay = entry.DateDay,
                StartOdometerKm = entry.StartOdometerKm, EndOdometerKm = entry.EndOdometerKm, ManualDistanceKm = entry.ManualDistanceKm,
                UsageType = entry.UsageType.HasValue ? entry.UsageType.Value.ToString() : null, OtherDescription = entry.OtherUsageDescription, OwnershipType = null, OwnershipStatus = null, TransitionFromPeriodId = null, TransitionOn = null,
            };
        var ownership = from vehicle in vehicles
            join period in db.OwnershipPeriods.AsNoTracking() on vehicle.Id equals period.VehicleId
            where period.UserId == userId && period.DeletedAt == null
            select new TimelineEntry
            {
                Id = period.Id, VehicleId = vehicle.Id, ManufacturerName = vehicle.ManufacturerName, ModelName = vehicle.ModelName,
                Nickname = vehicle.Nickname, IsDrivingEvent = false,
                StartYear = period.FromYear, StartMonth = period.FromMonth, StartDay = period.FromDay,
                EndYear = period.UntilYear, EndMonth = period.UntilMonth, EndDay = period.UntilDay,
                AnchorYear = period.FromYear ?? period.UntilYear,
                AnchorMonth = period.FromYear.HasValue ? period.FromMonth : period.UntilMonth,
                AnchorDay = period.FromYear.HasValue ? period.FromDay : period.UntilDay,
                StartOdometerKm = null, EndOdometerKm = null, ManualDistanceKm = null, UsageType = null, OtherDescription = period.OtherDescription,
                OwnershipType = period.Type.HasValue ? period.Type.Value.ToString() : null, OwnershipStatus = period.Status.ToString(), TransitionFromPeriodId = period.TransitionFromPeriodId, TransitionOn = period.TransitionOn,
            };
        IQueryable<TimelineEntry> query = usageType is null ? events.Concat(ownership) : events;
        if (dated.HasValue)
            query = query.Where(row => row.AnchorYear.HasValue == dated.Value);
        var total = await query.LongCountAsync(cancellationToken);
        var entries = await query.OrderByDescending(row => row.AnchorYear.HasValue).ThenByDescending(row => row.AnchorYear)
            .ThenByDescending(row => row.AnchorMonth.HasValue).ThenByDescending(row => row.AnchorMonth)
            .ThenByDescending(row => row.AnchorDay.HasValue).ThenByDescending(row => row.AnchorDay).ThenByDescending(row => row.Id)
            .Skip(offset).Take(limit).ToArrayAsync(cancellationToken);
        entries = await TimelinePlates.AttachAsync(db, userId, today, entries, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new TimelinePage(entries, total);
    }
}
