using CarTrack.Domain.History;
using CarTrack.Domain.Plates;

namespace CarTrack.Application.Vehicles;

public sealed record VehicleLookupSummary(Guid Id, string ManufacturerName, string ModelName, string? Nickname);
public sealed record LookupAssignment(PlateAssignment Assignment, LicensePlate Plate, VehicleLookupSummary Vehicle);
public sealed record LookupObservation(PlateObservation Observation, LicensePlate Plate, VehicleLookupSummary Vehicle, HistoricalDate? Date, HistoricalDate? EndDate);
public sealed record PlateLookupData(IReadOnlyList<LookupAssignment> Assignments, IReadOnlyList<LookupObservation> Observations);

public interface IVehicleLookupStore
{
    Task<VehicleLookupSummary?> FindByVinAsync(Guid userId, string normalizedVin, CancellationToken cancellationToken);
    Task<PlateLookupData> FindByPlateAsync(Guid userId, PlateNumber number, CancellationToken cancellationToken);
}
