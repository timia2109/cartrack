namespace CarTrack.Domain.Users;

public sealed class UserCatalogVehicleTypePreference
{
    public Guid UserId { get; init; }
    public Guid CatalogVehicleTypeId { get; init; }
    public bool Enabled { get; set; }
}
