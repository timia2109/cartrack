using CarTrack.Domain.Vehicles;

namespace CarTrack.Application.Vehicles;

public sealed record VehiclePage(IReadOnlyList<Vehicle> Vehicles, long Total);

public interface IVehicleStore
{
    Task<VehiclePage> ReadActiveAsync(Guid userId, int offset, int limit, CancellationToken cancellationToken);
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
