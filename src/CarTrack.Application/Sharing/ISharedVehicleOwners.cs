using CarTrack.Domain.History;

namespace CarTrack.Application.Sharing;

public sealed record SharedVehicleOwners(IReadOnlyList<DirectoryUser> Owners, bool IsCurrentOwner);

public interface ISharedVehicleOwners
{
    Task<SharedVehicleOwners?> ReadAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken);
    Task<bool> EndAsync(Guid userId, Guid vehicleId, HistoricalDate date, CancellationToken cancellationToken, bool? confirmHistoricalProfile = null, IReadOnlyList<Guid>? imageIds = null);
}
