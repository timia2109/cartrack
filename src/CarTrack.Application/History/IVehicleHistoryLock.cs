using CarTrack.Domain.Vehicles;

namespace CarTrack.Application.History;

public interface IVehicleHistoryLock
{
    Task<IVehicleHistoryTransaction> BeginNewAsync(Vehicle vehicle, CancellationToken cancellationToken);
    Task<IVehicleHistoryTransaction?> TryLockAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken,
        bool includeDeleted = false);
}

public interface IVehicleHistoryTransaction : IAsyncDisposable
{
    Vehicle Vehicle { get; }
    Task CommitAsync(CancellationToken cancellationToken);
}
