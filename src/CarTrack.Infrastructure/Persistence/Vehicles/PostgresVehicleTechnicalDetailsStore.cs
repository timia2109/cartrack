using CarTrack.Application.Vehicles;
using CarTrack.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Vehicles;

internal sealed class PostgresVehicleTechnicalDetailsStore(CarTrackDbContext db) : IVehicleTechnicalDetailsStore
{
    public Task<VehicleTechnicalDetails?> FindActiveAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken) =>
        db.VehicleTechnicalDetails.SingleOrDefaultAsync(details => details.UserId == userId && details.VehicleId == vehicleId &&
            db.Vehicles.Any(vehicle => vehicle.Id == details.VehicleId && vehicle.UserId == userId && vehicle.DeletedAt == null), cancellationToken);

    public void Add(VehicleTechnicalDetails details) => db.VehicleTechnicalDetails.Add(details);

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new TechnicalDetailsConflictException("technical_details_version_conflict");
        }
    }
}
