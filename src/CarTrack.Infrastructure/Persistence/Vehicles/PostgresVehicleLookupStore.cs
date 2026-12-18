using System.Data;
using CarTrack.Application.Vehicles;
using CarTrack.Domain.Plates;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Vehicles;

internal sealed class PostgresVehicleLookupStore(CarTrackDbContext db) : IVehicleLookupStore
{
    public Task<VehicleLookupSummary?> FindByVinAsync(Guid userId, string normalizedVin, CancellationToken cancellationToken) => db.Vehicles.AsNoTracking()
        .Where(vehicle => vehicle.UserId == userId && vehicle.DeletedAt == null && vehicle.Vin == normalizedVin)
        .Select(vehicle => new VehicleLookupSummary(vehicle.Id, vehicle.ManufacturerName, vehicle.ModelName, vehicle.Nickname))
        .SingleOrDefaultAsync(cancellationToken);

    public async Task<PlateLookupData> FindByPlateAsync(Guid userId, PlateNumber number, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var plates = db.LicensePlates.AsNoTracking().Where(plate => plate.UserId == userId && plate.CountryCode == number.CountryCode &&
            plate.NormalizedValue == number.NormalizedValue && (number.CanonicalValue == null || plate.CanonicalValue == null || plate.CanonicalValue == number.CanonicalValue));
        var assignments = await (from plate in plates
            join assignment in db.PlateAssignments.AsNoTracking() on plate.Id equals assignment.LicensePlateId
            join vehicle in db.Vehicles.AsNoTracking() on assignment.VehicleId equals vehicle.Id
            where assignment.UserId == userId && vehicle.UserId == userId && assignment.DeletedAt == null && vehicle.DeletedAt == null
            orderby assignment.ValidFromYear descending, assignment.ValidFromMonth descending, assignment.ValidFromDay descending, assignment.Id
            select new LookupAssignment(assignment, plate, new VehicleLookupSummary(vehicle.Id, vehicle.ManufacturerName, vehicle.ModelName, vehicle.Nickname)))
            .ToArrayAsync(cancellationToken);
        var observed = await (from plate in plates
            join observation in db.PlateObservations.AsNoTracking() on plate.Id equals observation.LicensePlateId
            join entry in db.DrivingEvents.AsNoTracking() on observation.DrivingEventId equals entry.Id
            join vehicle in db.Vehicles.AsNoTracking() on entry.VehicleId equals vehicle.Id
            where observation.UserId == userId && entry.UserId == userId && vehicle.UserId == userId &&
                observation.DeletedAt == null && entry.DeletedAt == null && vehicle.DeletedAt == null
            orderby entry.DateYear.HasValue descending, entry.DateYear descending, entry.DateMonth descending, entry.DateDay descending, observation.Id
            select new { Observation = observation, Plate = plate, Entry = entry, Vehicle = new VehicleLookupSummary(vehicle.Id, vehicle.ManufacturerName, vehicle.ModelName, vehicle.Nickname) })
            .ToArrayAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PlateLookupData(assignments, observed.Select(row => new LookupObservation(row.Observation, row.Plate, row.Vehicle, row.Entry.Date, row.Entry.EndDate)).ToArray());
    }
}
