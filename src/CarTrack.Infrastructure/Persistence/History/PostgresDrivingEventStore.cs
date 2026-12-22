using System.Data;
using CarTrack.Application.History;
using CarTrack.Application.Sharing;
using CarTrack.Domain.History;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.History;

internal sealed class PostgresDrivingEventStore(CarTrackDbContext db, HistoryCalendar calendar) : IDrivingEventStore
{
    public async Task<DrivingEventPage?> ReadActiveAsync(Guid userId, Guid vehicleId, int offset, int limit, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var reference = await db.Vehicles.AsNoTracking().SingleOrDefaultAsync(vehicle => vehicle.Id == vehicleId &&
            vehicle.UserId == userId && vehicle.DeletedAt == null, cancellationToken);
        if (reference is null)
            return null;
        var query = ActiveEvents(userId, vehicleId).AsNoTracking();
        if (!reference.IsHistoricalSnapshot)
        {
            var group = db.Vehicles.Where(vehicle => vehicle.PhysicalVehicleId == reference.PhysicalVehicleId &&
                vehicle.DeletedAt == null && !vehicle.IsHistoricalSnapshot);
            var hasOtherMembers = await group.AnyAsync(vehicle => vehicle.Id != vehicleId, cancellationToken);
            var ownPeriods = hasOtherMembers ? await db.OwnershipPeriods.AsNoTracking().Where(period =>
                period.UserId == userId && period.VehicleId == vehicleId && period.DeletedAt == null).ToArrayAsync(cancellationToken) : [];
            if (!hasOtherMembers || ownPeriods.Any(period => period.IsCurrentOn(calendar.Today)))
            {
                query = db.DrivingEvents.AsNoTracking().Where(entry => entry.DeletedAt == null &&
                    db.Vehicles.Any(vehicle => vehicle.Id == entry.VehicleId && vehicle.UserId == entry.UserId && vehicle.DeletedAt == null) &&
                    (group.Any(vehicle => vehicle.Id == entry.VehicleId && vehicle.UserId == entry.UserId) ||
                     db.SharedDriveLinks.Any(link => link.PhysicalVehicleId == reference.PhysicalVehicleId && link.DrivingEventId == entry.Id)));
            }
        }
        var total = await query.LongCountAsync(cancellationToken);
        var rows = await query.OrderByDescending(entry => entry.DateYear.HasValue).ThenByDescending(entry => entry.DateYear)
            .ThenByDescending(entry => entry.DateMonth.HasValue).ThenByDescending(entry => entry.DateMonth)
            .ThenByDescending(entry => entry.DateDay.HasValue).ThenByDescending(entry => entry.DateDay)
            .ThenByDescending(entry => entry.Id).Skip(offset).Take(limit).ToArrayAsync(cancellationToken);
        var driverIds = rows.Select(entry => entry.UserId).Distinct().ToArray();
        var drivers = await db.Users.AsNoTracking().Where(user => driverIds.Contains(user.Id))
            .Select(user => new DirectoryUser(user.Id, user.DisplayName, user.UserName)).ToDictionaryAsync(driver => driver.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new DrivingEventPage(rows, total, drivers);
    }

    public Task<DrivingEvent?> FindActiveAsync(Guid userId, Guid vehicleId, Guid eventId, CancellationToken cancellationToken) =>
        ActiveEvents(userId, vehicleId).SingleOrDefaultAsync(entry => entry.Id == eventId, cancellationToken);

    public async Task<IReadOnlyList<DrivingEvent>> ReadOtherDatedEventsAsync(Guid userId, Guid vehicleId, Guid? excludedId,
        CancellationToken cancellationToken) => await ActiveEvents(userId, vehicleId).AsNoTracking()
            .Where(entry => entry.DateYear.HasValue && entry.Id != excludedId).OrderBy(entry => entry.Id).ToArrayAsync(cancellationToken);

    public void Add(DrivingEvent entry) => db.DrivingEvents.Add(entry);

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new HistoryVersionConflictException();
        }
    }

    private IQueryable<DrivingEvent> ActiveEvents(Guid userId, Guid vehicleId) => db.DrivingEvents.Where(entry =>
        entry.UserId == userId && entry.VehicleId == vehicleId && entry.DeletedAt == null &&
        db.Vehicles.Any(vehicle => vehicle.Id == entry.VehicleId && vehicle.UserId == entry.UserId && vehicle.DeletedAt == null));
}
