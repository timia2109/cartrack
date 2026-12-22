using CarTrack.Application.History;
using CarTrack.Application.Vehicles;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CarTrack.Infrastructure.Persistence.History;

internal sealed class PostgresVehicleHistoryLock(CarTrackDbContext db, IVehicleStore vehicles, HistoryCalendar calendar) : IVehicleHistoryLock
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
            // Every personal reference to a physical vehicle uses the same transaction lock.
            var physical = await db.PhysicalVehicles.FromSqlInterpolated($"""
                SELECT physical.* FROM public."PhysicalVehicles" physical
                JOIN public."Vehicles" personal ON personal."PhysicalVehicleId" = physical."Id"
                WHERE personal."UserId" = {userId} AND personal."Id" = {vehicleId}
                    AND ({includeDeleted} OR personal."DeletedAt" IS NULL)
                FOR UPDATE OF physical
                """).SingleOrDefaultAsync(cancellationToken);
            if (physical is null)
            {
                await transaction.DisposeAsync();
                return null;
            }
            var vehicle = await db.Vehicles.FromSqlInterpolated($"""
                SELECT * FROM public."Vehicles"
                WHERE "UserId" = {userId} AND "Id" = {vehicleId} AND "PhysicalVehicleId" = {physical.Id}
                    AND ({includeDeleted} OR "DeletedAt" IS NULL)
                FOR UPDATE
                """).SingleOrDefaultAsync(cancellationToken);
            if (vehicle is not null)
            {
                await SharedMembershipLifecycle.RefreshAsync(db, physical.Id, calendar.Today, calendar.Now, calendar, cancellationToken);
                return new HistoryTransaction(transaction, vehicle);
            }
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
