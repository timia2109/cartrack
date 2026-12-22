using CarTrack.Application.History;
using CarTrack.Domain.Vehicles;

namespace CarTrack.Application.Vehicles;

public sealed class VehicleTechnicalDetailsService(IVehicleTechnicalDetailsStore store, IVehicleHistoryLock historyLock)
{
    public Task<VehicleTechnicalDetails?> FindAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken) =>
        store.FindActiveAsync(userId, vehicleId, cancellationToken);

    public async Task<VehicleTechnicalDetails?> WriteAsync(Guid userId, Guid vehicleId, Guid? version, TechnicalProfile profile,
        CancellationToken cancellationToken)
    {
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null)
            return null;
        if (transaction.Vehicle.IsHistoricalSnapshot)
            throw new TechnicalDetailsConflictException("historical_vehicle_readonly");
        var details = await store.FindActiveAsync(userId, vehicleId, cancellationToken);
        if (version is null)
        {
            if (details is not null)
                throw new TechnicalDetailsConflictException("technical_details_already_exist");
            details = VehicleTechnicalDetails.Create(userId, vehicleId, profile);
            store.Add(details);
        }
        else
        {
            if (details is null)
                return null;
            if (details.Version != version)
                throw new TechnicalDetailsConflictException("technical_details_version_conflict");
            details.Change(profile);
        }
        await store.SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return details;
    }
}
