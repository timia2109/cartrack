using CarTrack.Domain.Images;
using CarTrack.Domain.Vehicles;

namespace CarTrack.Application.Images;

public sealed record VehicleImageInfo(Guid Id, Guid VehicleId, Guid Version, VehicleImageSource Source, bool IsPrimary, DateTimeOffset CreatedAt,
    int Width, int Height, string? SourceTitle, string? SourceUrl, string? Author, string? LicenseName, string? LicenseUrl, string? Credit, string? Changes);
public sealed record VehicleImageGallery(bool Enabled, int MaxUploadBytes, int MaxImages, Guid? MainImageId, IReadOnlyList<VehicleImageInfo> Images);

public interface IVehicleImageStore
{
    Task<Vehicle?> FindActiveVehicleAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken);
    Task<IReadOnlyList<VehicleImageInfo>?> ReadAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken);
    Task<byte[]?> ReadContentAsync(Guid userId, Guid vehicleId, Guid imageId, bool thumbnail, CancellationToken cancellationToken);
    Task<int> CountAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken);
    Task<VehicleImage?> FindAsync(Guid userId, Guid vehicleId, Guid imageId, CancellationToken cancellationToken);
    Task ClearPrimaryAsync(Guid userId, Guid vehicleId, Guid exceptId, CancellationToken cancellationToken);
    Task<PublicVehicleImageContent> ResolvePublicAsync(PublicVehicleImageContent image, CancellationToken cancellationToken);
    void Add(VehicleImage image);
    Task RemoveAsync(VehicleImage image, CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
}
