using CarTrack.Domain.History;
using CarTrack.Domain.Plates;

namespace CarTrack.Application.Plates;

public sealed record PlateSelection(Guid? ExistingId, string? CountryCode, string? DisplayValue);
public sealed record PlateAssignmentDetail(PlateAssignment Assignment, LicensePlate Plate);
public sealed record PlateObservationDetail(PlateObservation Observation, LicensePlate Plate);

public interface IPlateStore
{
    Task<LicensePlate?> ResolveAsync(Guid userId, PlateSelection selection, CancellationToken cancellationToken);
    Task<bool> LockPlatesAsync(Guid userId, IReadOnlyCollection<Guid> plateIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlateAssignment>?> LoadVehicleAssignmentsAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlateAssignment>> LoadPlateAssignmentsAsync(Guid userId, IReadOnlyCollection<Guid> plateIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlateAssignmentDetail>?> ReadAssignmentsAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken);
    Task<DrivingEvent?> FindActiveEventAsync(Guid userId, Guid vehicleId, Guid eventId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlateObservation>> LoadObservationsAsync(Guid userId, Guid eventId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlateObservationDetail>?> ReadObservationsAsync(Guid userId, Guid vehicleId, Guid eventId, CancellationToken cancellationToken);
    void Add(PlateAssignment assignment);
    void Add(PlateObservation observation);
    Task SaveAsync(CancellationToken cancellationToken);
}

public sealed class DuplicatePlateObservationException() : InvalidOperationException("The driving event already references this license plate.");
