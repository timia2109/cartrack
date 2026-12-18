using CarTrack.Domain.Plates;

namespace CarTrack.Application.RecycleBin;

public interface IRecycleBinStore
{
    Task<RecycleGraph?> ReadGraphAsync(Guid userId, Guid vehicleId, bool tracked, CancellationToken cancellationToken);
    Task<IReadOnlyList<RecycleGraph>> ReadDeletedGraphsAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<LicensePlate>> ReadPlatesAsync(Guid userId, Guid[] plateIds, CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
}

public sealed class RecycleVersionConflictException() : InvalidOperationException("The selected recycle bin data changed.");
