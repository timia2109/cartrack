using CarTrack.Application.History;
using CarTrack.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CarTrack.Infrastructure.Persistence.History;

internal sealed class PostgresVehicleHistoryLock(CarTrackDbContext db) : IVehicleHistoryLock
{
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
