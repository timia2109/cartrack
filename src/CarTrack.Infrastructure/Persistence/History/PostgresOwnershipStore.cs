using System.Data;
using CarTrack.Application.History;
using CarTrack.Domain.History;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CarTrack.Infrastructure.Persistence.History;

internal sealed class PostgresOwnershipStore(CarTrackDbContext db) : IOwnershipStore
{
    public async Task<OwnershipPage?> ReadActiveAsync(Guid userId, Guid vehicleId, int offset, int limit, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        if (!await db.Vehicles.AnyAsync(vehicle => vehicle.Id == vehicleId && vehicle.UserId == userId && vehicle.DeletedAt == null, cancellationToken))
            return null;
        var query = ActivePeriods(userId, vehicleId).AsNoTracking();
        var total = await query.LongCountAsync(cancellationToken);
        var periods = await query.OrderByDescending(period => period.FromYear.HasValue).ThenByDescending(period => period.FromYear)
            .ThenByDescending(period => period.FromMonth.HasValue).ThenByDescending(period => period.FromMonth)
            .ThenByDescending(period => period.FromDay.HasValue).ThenByDescending(period => period.FromDay).ThenByDescending(period => period.Id)
            .Skip(offset).Take(limit).ToArrayAsync(cancellationToken);
        var details = await ReadDetailsAsync(userId, periods, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new OwnershipPage(details, total);
    }

    public async Task<OwnershipDetails?> ReadDetailAsync(Guid userId, Guid vehicleId, Guid periodId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var period = await ActivePeriods(userId, vehicleId).AsNoTracking().SingleOrDefaultAsync(row => row.Id == periodId, cancellationToken);
        if (period is null)
            return null;
        var readings = await ReadDetailsAsync(userId, [period], cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return readings[0];
    }

    public async Task<IReadOnlyList<OwnershipPeriod>> LoadActiveAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken) =>
        await ActivePeriods(userId, vehicleId).OrderBy(row => row.Id).ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyList<OdometerReading>> LoadReadingsAsync(Guid userId, Guid periodId, CancellationToken cancellationToken) =>
        await db.OdometerReadings.Where(row => row.UserId == userId && row.OwnershipPeriodId == periodId && row.DeletedAt == null)
            .OrderBy(row => row.Id).ToArrayAsync(cancellationToken);

    public void Add(OwnershipPeriod period) => db.OwnershipPeriods.Add(period);
    public void Add(OdometerReading reading) => db.OdometerReadings.Add(reading);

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
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_OdometerReadings_OwnershipPeriodId_Kind" })
        {
            throw new DuplicateOdometerEndpointException();
        }
    }

    private IQueryable<OwnershipPeriod> ActivePeriods(Guid userId, Guid vehicleId) => db.OwnershipPeriods.Where(period =>
        period.UserId == userId && period.VehicleId == vehicleId && period.DeletedAt == null &&
        db.Vehicles.Any(vehicle => vehicle.Id == period.VehicleId && vehicle.UserId == period.UserId && vehicle.DeletedAt == null));

    private async Task<OwnershipDetails[]> ReadDetailsAsync(Guid userId, OwnershipPeriod[] periods, CancellationToken cancellationToken)
    {
        var ids = periods.Select(period => period.Id).ToArray();
        var readings = await db.OdometerReadings.AsNoTracking().Where(row => row.UserId == userId && ids.Contains(row.OwnershipPeriodId) && row.DeletedAt == null)
            .OrderBy(row => row.Kind).ThenBy(row => row.DateYear).ThenBy(row => row.DateMonth).ThenBy(row => row.DateDay).ThenBy(row => row.Id)
            .ToArrayAsync(cancellationToken);
        var byPeriod = readings.ToLookup(row => row.OwnershipPeriodId);
        return periods.Select(period => new OwnershipDetails(period, byPeriod[period.Id].ToArray())).ToArray();
    }
}
