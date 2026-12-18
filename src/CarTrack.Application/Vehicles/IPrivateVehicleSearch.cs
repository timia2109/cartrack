using CarTrack.Application.History;

namespace CarTrack.Application.Vehicles;

public sealed record PrivateVehicleSearchHit(Guid Id, string ManufacturerName, string ModelName, string? Nickname,
    string? VehicleType, int? BuildYear, int? ModelYear, CurrentPlateSummary? Plate);
public sealed record PrivateVehicleSearchPage(IReadOnlyList<PrivateVehicleSearchHit> Vehicles, long Total);

public interface IPrivateVehicleSearch
{
    Task<PrivateVehicleSearchPage> SearchAsync(Guid userId, string text, DateOnly today, int page, int limit, CancellationToken cancellationToken);
}
