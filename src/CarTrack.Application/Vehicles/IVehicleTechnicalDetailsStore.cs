using CarTrack.Domain.Vehicles;

namespace CarTrack.Application.Vehicles;

public interface IVehicleTechnicalDetailsStore
{
    Task<VehicleTechnicalDetails?> FindActiveAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken);
    void Add(VehicleTechnicalDetails details);
    Task SaveAsync(CancellationToken cancellationToken);
}

public sealed class TechnicalDetailsConflictException(string code) : InvalidOperationException("Technical details changed concurrently.")
{
    public string Code { get; } = code;
}
