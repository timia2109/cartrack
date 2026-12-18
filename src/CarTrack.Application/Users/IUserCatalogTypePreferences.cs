namespace CarTrack.Application.Users;

public sealed record CatalogVehicleTypePreference(Guid Id, long ExternalId, string Name, bool Enabled);

public interface IUserCatalogTypePreferences
{
    Task<IReadOnlyList<CatalogVehicleTypePreference>> ReadAsync(Guid userId, string provider, CancellationToken cancellationToken);
    Task<bool> SetAsync(Guid userId, string provider, Guid vehicleTypeId, bool enabled, CancellationToken cancellationToken);
}
