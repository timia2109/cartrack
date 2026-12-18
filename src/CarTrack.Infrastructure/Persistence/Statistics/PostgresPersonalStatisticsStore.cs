using System.Data;
using CarTrack.Application.Statistics;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Statistics;

internal sealed class PostgresPersonalStatisticsStore(CarTrackDbContext db) : IPersonalStatisticsStore
{
    public async Task<PersonalStatisticsSnapshot> ReadAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var vehicles = db.Vehicles.AsNoTracking().Where(vehicle => vehicle.UserId == userId && vehicle.DeletedAt == null);
        var events = from vehicle in vehicles join entry in db.DrivingEvents.AsNoTracking() on vehicle.Id equals entry.VehicleId
            where entry.UserId == userId && entry.DeletedAt == null select entry;
        var periods = from vehicle in vehicles join period in db.OwnershipPeriods.AsNoTracking() on vehicle.Id equals period.VehicleId
            where period.UserId == userId && period.DeletedAt == null select period;
        var readings = from period in periods join reading in db.OdometerReadings.AsNoTracking() on period.Id equals reading.OwnershipPeriodId
            where reading.UserId == userId && reading.DeletedAt == null select reading;
        var technical = from vehicle in vehicles join details in db.VehicleTechnicalDetails.AsNoTracking() on vehicle.Id equals details.VehicleId
            where details.UserId == userId select details;
        var result = new PersonalStatisticsSnapshot(await vehicles.ToArrayAsync(cancellationToken), await events.ToArrayAsync(cancellationToken),
            await periods.ToArrayAsync(cancellationToken), await readings.ToArrayAsync(cancellationToken), await technical.ToArrayAsync(cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}
