using CarTrack.Application.History;
using CarTrack.Application.Plates;
using CarTrack.Domain.History;
using CarTrack.Domain.Plates;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CarTrack.Infrastructure.Persistence.Plates;

internal sealed class PostgresPlateStore(CarTrackDbContext db) : IPlateStore
{
    public async Task<LicensePlate?> ResolveAsync(Guid userId, PlateSelection selection, CancellationToken cancellationToken)
    {
        if (selection.ExistingId is { } id)
        {
            if (selection.CountryCode is not null || selection.DisplayValue is not null)
                throw new HistoryValidationException("invalid_plate_selection");
            return await db.LicensePlates.AsNoTracking().SingleOrDefaultAsync(plate => plate.UserId == userId && plate.Id == id, cancellationToken);
        }
        if (selection.CountryCode is null || selection.DisplayValue is null)
            throw new HistoryValidationException("invalid_plate_selection");
        var number = PlateNumber.FromInput(selection.CountryCode, selection.DisplayValue);
        if (number.CanonicalValue is { } canonical)
        {
            var existing = await db.LicensePlates.AsNoTracking().SingleOrDefaultAsync(plate => plate.UserId == userId &&
                plate.CountryCode == number.CountryCode && plate.CanonicalValue == canonical, cancellationToken);
            if (existing is not null)
                return existing;
        }
        var created = LicensePlate.Create(userId, number);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO public."LicensePlates" ("Id", "UserId", "CountryCode", "DisplayValue", "NormalizedValue", "CanonicalValue")
            VALUES ({created.Id}, {userId}, {created.CountryCode}, {created.DisplayValue}, {created.NormalizedValue}, {created.CanonicalValue})
            ON CONFLICT ("UserId", "CountryCode", "CanonicalValue") WHERE "CanonicalValue" IS NOT NULL DO NOTHING
            """, cancellationToken);
        return created.CanonicalValue is null ? created : await db.LicensePlates.AsNoTracking().SingleAsync(plate =>
            plate.UserId == userId && plate.CountryCode == created.CountryCode && plate.CanonicalValue == created.CanonicalValue, cancellationToken);
    }

    public async Task<bool> LockPlatesAsync(Guid userId, IReadOnlyCollection<Guid> plateIds, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Plate locks require the vehicle write transaction.");
        foreach (var id in plateIds.Distinct().Order())
        {
            var locked = await db.LicensePlates.FromSqlInterpolated($"""
                SELECT * FROM public."LicensePlates" WHERE "Id" = {id} AND "UserId" = {userId} FOR UPDATE
                """).AsNoTracking().SingleOrDefaultAsync(cancellationToken);
            if (locked is null)
                return false;
        }
        return true;
    }

    public async Task<IReadOnlyList<PlateAssignment>?> LoadVehicleAssignmentsAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken)
    {
        if (!await db.Vehicles.AnyAsync(row => row.UserId == userId && row.Id == vehicleId && row.DeletedAt == null, cancellationToken))
            return null;
        return await ActiveAssignments(userId).Where(row => row.VehicleId == vehicleId).OrderBy(row => row.Id).ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PlateAssignment>> LoadPlateAssignmentsAsync(Guid userId, IReadOnlyCollection<Guid> plateIds, CancellationToken cancellationToken)
    {
        var ids = plateIds.ToArray();
        return await ActiveAssignments(userId).Where(row => ids.Contains(row.LicensePlateId)).OrderBy(row => row.Id).ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PlateAssignmentDetail>?> ReadAssignmentsAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken)
    {
        if (!await db.Vehicles.AnyAsync(row => row.UserId == userId && row.Id == vehicleId && row.DeletedAt == null, cancellationToken))
            return null;
        return await (from assignment in ActiveAssignments(userId).AsNoTracking()
            join plate in db.LicensePlates.AsNoTracking() on assignment.LicensePlateId equals plate.Id
            where assignment.VehicleId == vehicleId
            orderby assignment.ValidFromYear descending, assignment.ValidFromMonth descending, assignment.ValidFromDay descending, assignment.Id
            select new PlateAssignmentDetail(assignment, plate)).ToArrayAsync(cancellationToken);
    }

    public Task<DrivingEvent?> FindActiveEventAsync(Guid userId, Guid vehicleId, Guid eventId, CancellationToken cancellationToken) => db.DrivingEvents
        .SingleOrDefaultAsync(row => row.UserId == userId && row.VehicleId == vehicleId && row.Id == eventId && row.DeletedAt == null &&
            db.Vehicles.Any(vehicle => vehicle.UserId == userId && vehicle.Id == vehicleId && vehicle.DeletedAt == null), cancellationToken);

    public async Task<IReadOnlyList<PlateObservation>> LoadObservationsAsync(Guid userId, Guid eventId, CancellationToken cancellationToken) =>
        await db.PlateObservations.Where(row => row.UserId == userId && row.DrivingEventId == eventId && row.DeletedAt == null)
            .OrderBy(row => row.Id).ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyList<PlateObservationDetail>?> ReadObservationsAsync(Guid userId, Guid vehicleId, Guid eventId, CancellationToken cancellationToken)
    {
        if (await FindActiveEventAsync(userId, vehicleId, eventId, cancellationToken) is null)
            return null;
        return await (from observation in db.PlateObservations.AsNoTracking()
            join plate in db.LicensePlates.AsNoTracking() on observation.LicensePlateId equals plate.Id
            where observation.UserId == userId && observation.DrivingEventId == eventId && observation.DeletedAt == null
            orderby observation.Id
            select new PlateObservationDetail(observation, plate)).ToArrayAsync(cancellationToken);
    }

    public void Add(PlateAssignment assignment) => db.PlateAssignments.Add(assignment);
    public void Add(PlateObservation observation) => db.PlateObservations.Add(observation);

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new HistoryVersionConflictException();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_PlateObservations_DrivingEventId_LicensePlateId" })
        {
            throw new DuplicatePlateObservationException();
        }
    }

    private IQueryable<PlateAssignment> ActiveAssignments(Guid userId) => db.PlateAssignments.Where(row => row.UserId == userId && row.DeletedAt == null &&
        db.Vehicles.Any(vehicle => vehicle.Id == row.VehicleId && vehicle.UserId == row.UserId && vehicle.DeletedAt == null));
}
