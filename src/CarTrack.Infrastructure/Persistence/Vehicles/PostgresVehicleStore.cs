using System.Data;
using CarTrack.Application.Vehicles;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence.History;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CarTrack.Infrastructure.Persistence.Vehicles;

internal sealed class PostgresVehicleStore(CarTrackDbContext db) : IVehicleStore
{
    public async Task<VehiclePage> ReadActiveAsync(Guid userId, DateOnly today, int offset, int limit, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var query = db.Vehicles.AsNoTracking().Where(vehicle => vehicle.UserId == userId && vehicle.DeletedAt == null);
        var total = await query.LongCountAsync(cancellationToken);
        var vehicles = await query.OrderByDescending(vehicle => vehicle.CreatedAt).ThenByDescending(vehicle => vehicle.Id)
            .Skip(offset).Take(limit).ToArrayAsync(cancellationToken);
        var plates = await CurrentPlates.ReadAsync(db, userId, vehicles.Select(vehicle => vehicle.Id).ToArray(), today, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new VehiclePage(vehicles, total, plates);
    }

    public Task<Vehicle?> FindActiveAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken) => db.Vehicles
        .SingleOrDefaultAsync(vehicle => vehicle.UserId == userId && vehicle.Id == vehicleId && vehicle.DeletedAt == null, cancellationToken);

    public void Add(Vehicle vehicle) => db.Vehicles.Add(vehicle);

    public async Task SaveAsync(Vehicle vehicle, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new VehicleVersionConflictException();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Vehicles_UserId_Vin" })
        {
            db.ChangeTracker.Clear();
            var existing = await db.Vehicles.AsNoTracking()
                .Where(row => row.UserId == vehicle.UserId && row.Id != vehicle.Id && row.DeletedAt == null && row.Vin == vehicle.Vin)
                .Select(row => (Guid?)row.Id).SingleOrDefaultAsync(cancellationToken);
            throw new DuplicateVehicleVinException(existing);
        }
    }
}
