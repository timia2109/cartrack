using CarTrack.Application.Images;
using CarTrack.Domain.Images;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Images;

internal sealed class PostgresMainVehicleImages(CarTrackDbContext db) : IMainVehicleImages
{
    public async Task<IReadOnlyDictionary<Guid, Guid>> ReadAsync(Guid userId, IReadOnlyCollection<Guid> vehicleIds, CancellationToken cancellationToken)
    {
        if (vehicleIds.Count == 0) return new Dictionary<Guid, Guid>();
        var ids = vehicleIds.Distinct().ToArray();
        return await db.VehicleImages.AsNoTracking()
            .Where(image => image.UserId == userId && ids.Contains(image.VehicleId) && image.DeletedAt == null &&
                db.Vehicles.Any(vehicle => vehicle.Id == image.VehicleId && vehicle.UserId == userId && vehicle.DeletedAt == null))
            .GroupBy(image => image.VehicleId)
            .Select(group => group.OrderByDescending(image => image.IsPrimary)
                .ThenBy(image => image.Source == VehicleImageSource.Upload ? 0 : 1)
                .ThenBy(image => image.CreatedAt).ThenBy(image => image.Id)
                .Select(image => new { image.VehicleId, image.Id }).First())
            .ToDictionaryAsync(row => row.VehicleId, row => row.Id, cancellationToken);
    }
}
