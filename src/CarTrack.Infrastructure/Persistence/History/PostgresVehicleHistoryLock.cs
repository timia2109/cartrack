using CarTrack.Application.History;
using CarTrack.Application.Vehicles;
using CarTrack.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CarTrack.Infrastructure.Persistence.History;

internal sealed class PostgresVehicleHistoryLock(CarTrackDbContext db, IVehicleStore vehicles) : IVehicleHistoryLock
{
    public async Task<IVehicleHistoryTransaction> BeginNewAsync(Vehicle vehicle, CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            vehicles.Add(vehicle);
            await vehicles.SaveAsync(vehicle, cancellationToken);
            return new HistoryTransaction(transaction, vehicle);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public async Task<IVehicleHistoryTransaction?> TryLockAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken,
        bool includeDeleted = false)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var vehicle = await db.Vehicles.FromSqlInterpolated($"""
                SELECT * FROM public."Vehicles"
                WHERE "UserId" = {userId} AND "Id" = {vehicleId} AND ({includeDeleted} OR "DeletedAt" IS NULL)
                FOR UPDATE
                """).SingleOrDefaultAsync(cancellationToken);
            if (vehicle is not null)
                return new HistoryTransaction(transaction, vehicle);
            await transaction.DisposeAsync();
            return null;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private sealed class HistoryTransaction(IDbContextTransaction transaction, Vehicle vehicle) : IVehicleHistoryTransaction
    {
        public Vehicle Vehicle { get; } = vehicle;
        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
