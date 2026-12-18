using CarTrack.Domain.Vehicles;
using CarTrack.Application.History;

namespace CarTrack.Application.Vehicles;

public sealed record VehiclePage(IReadOnlyList<Vehicle> Vehicles, long Total, IReadOnlyDictionary<Guid, CurrentPlateSummary> Plates);

public interface IVehicleStore
{
    Task<VehiclePage> ReadActiveAsync(Guid userId, DateOnly today, int offset, int limit, CancellationToken cancellationToken);
    Task<Vehicle?> FindActiveAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken);
    void Add(Vehicle vehicle);
    Task SaveAsync(Vehicle vehicle, CancellationToken cancellationToken);
}

public sealed class VehicleVersionConflictException() : InvalidOperationException("The vehicle changed concurrently.");

public sealed class DuplicateVehicleVinException(Guid? existingVehicleId) : InvalidOperationException("Another active vehicle has the same identification number.")
{
    public Guid? ExistingVehicleId { get; } = existingVehicleId;
}

public sealed class VehicleValidationException(string code) : ArgumentException("The vehicle profile is invalid.")
{
    public string Code { get; } = code;
}
