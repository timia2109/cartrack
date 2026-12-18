namespace CarTrack.Application.Images;

public interface IMainVehicleImages
{
    Task<IReadOnlyDictionary<Guid, Guid>> ReadAsync(Guid userId, IReadOnlyCollection<Guid> vehicleIds, CancellationToken cancellationToken);
}
