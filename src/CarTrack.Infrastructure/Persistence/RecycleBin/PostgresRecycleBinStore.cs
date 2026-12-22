using System.Data;
using CarTrack.Application.RecycleBin;
using CarTrack.Application.History;
using CarTrack.Domain.Plates;
using Npgsql;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.RecycleBin;

internal sealed class PostgresRecycleBinStore(CarTrackDbContext db, IVehicleHistoryLock historyLock) : IRecycleBinStore
{
    public async Task<RecycleGraph?> ReadGraphAsync(Guid userId, Guid vehicleId, bool tracked, CancellationToken cancellationToken)
    {
        if (tracked)
            return (await LoadGraphsAsync(userId, [vehicleId], true, cancellationToken)).SingleOrDefault();
        if (db.Database.CurrentTransaction is not null)
            return (await LoadGraphsAsync(userId, [vehicleId], false, cancellationToken)).SingleOrDefault();
        await RefreshSharedMembershipsAsync(userId, vehicleId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var result = (await LoadGraphsAsync(userId, [vehicleId], false, cancellationToken)).SingleOrDefault();
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<IReadOnlyList<RecycleGraph>> ReadDeletedGraphsAsync(Guid userId, CancellationToken cancellationToken)
    {
        await RefreshSharedMembershipsAsync(userId, null, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var vehicles = db.Vehicles.AsNoTracking().Where(row => row.UserId == userId);
        var events = db.DrivingEvents.AsNoTracking().Where(row => row.UserId == userId);
        var periods = db.OwnershipPeriods.AsNoTracking().Where(row => row.UserId == userId);
        var ids = await vehicles.Where(row => row.DeletedAt != null).Select(row => row.Id)
            .Union(db.VehicleImages.Where(row => row.UserId == userId && row.DeletedAt != null).Select(row => row.VehicleId))
            .Union(events.Where(row => row.DeletedAt != null).Select(row => row.VehicleId))
            .Union(periods.Where(row => row.DeletedAt != null).Select(row => row.VehicleId))
            .Union(db.PlateAssignments.Where(row => row.UserId == userId && row.DeletedAt != null).Select(row => row.VehicleId))
            .Union(from reading in db.OdometerReadings join period in periods on reading.OwnershipPeriodId equals period.Id
                where reading.UserId == userId && reading.DeletedAt != null select period.VehicleId)
            .Union(from observation in db.PlateObservations join entry in events on observation.DrivingEventId equals entry.Id
                where observation.UserId == userId && observation.DeletedAt != null select entry.VehicleId)
            .ToArrayAsync(cancellationToken);
        var graphs = await LoadGraphsAsync(userId, ids, false, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return graphs;
    }

    private async Task RefreshSharedMembershipsAsync(Guid userId, Guid? vehicleId, CancellationToken cancellationToken)
    {
        var shared = await db.Vehicles.AsNoTracking().Where(vehicle => vehicle.UserId == userId && vehicle.DeletedAt == null &&
            (vehicleId == null || vehicle.Id == vehicleId) && db.Vehicles.Any(other => other.PhysicalVehicleId == vehicle.PhysicalVehicleId &&
                other.Id != vehicle.Id && other.DeletedAt == null)).Select(vehicle => vehicle.Id).ToArrayAsync(cancellationToken);
        foreach (var id in shared)
        {
            await using var membership = await historyLock.TryLockAsync(userId, id, cancellationToken);
            if (membership is not null) await membership.CommitAsync(cancellationToken);
        }
    }

    private async Task<RecycleGraph[]> LoadGraphsAsync(Guid userId, Guid[] vehicleIds, bool tracked, CancellationToken cancellationToken)
    {
        if (vehicleIds.Length == 0)
            return [];
        var vehicles = await Track(db.Vehicles.Where(row => row.UserId == userId && vehicleIds.Contains(row.Id)), tracked).ToArrayAsync(cancellationToken);
        var images = await db.VehicleImages.AsNoTracking().Where(row => row.UserId == userId && vehicleIds.Contains(row.VehicleId) && row.DeletedAt == null)
            .Select(row => new { row.VehicleId, row.Id, row.Version }).ToArrayAsync(cancellationToken);
        var deletedImages = await Track(db.VehicleImages.Where(row => row.UserId == userId && vehicleIds.Contains(row.VehicleId) && row.DeletedAt != null), tracked).ToArrayAsync(cancellationToken);
        var details = await Track(db.VehicleTechnicalDetails.Where(row => row.UserId == userId && vehicleIds.Contains(row.VehicleId)), tracked).ToArrayAsync(cancellationToken);
        var entries = await Track(db.DrivingEvents.Where(row => row.UserId == userId && vehicleIds.Contains(row.VehicleId)), tracked).ToArrayAsync(cancellationToken);
        var periods = await Track(db.OwnershipPeriods.Where(row => row.UserId == userId && vehicleIds.Contains(row.VehicleId)), tracked).ToArrayAsync(cancellationToken);
        var assignments = await Track(db.PlateAssignments.Where(row => row.UserId == userId && vehicleIds.Contains(row.VehicleId)), tracked).ToArrayAsync(cancellationToken);
        var periodIds = periods.Select(row => row.Id).ToArray();
        var eventIds = entries.Select(row => row.Id).ToArray();
        var readings = await Track(db.OdometerReadings.Where(row => row.UserId == userId && periodIds.Contains(row.OwnershipPeriodId)), tracked).ToArrayAsync(cancellationToken);
        var observations = await Track(db.PlateObservations.Where(row => row.UserId == userId && eventIds.Contains(row.DrivingEventId)), tracked).ToArrayAsync(cancellationToken);
        return vehicles.Select(vehicle =>
        {
            var vehicleEvents = entries.Where(row => row.VehicleId == vehicle.Id).ToArray();
            var vehiclePeriods = periods.Where(row => row.VehicleId == vehicle.Id).ToArray();
            var ownEventIds = vehicleEvents.Select(row => row.Id).ToHashSet();
            var ownPeriodIds = vehiclePeriods.Select(row => row.Id).ToHashSet();
            return new RecycleGraph(vehicle, details.SingleOrDefault(row => row.VehicleId == vehicle.Id), vehicleEvents, vehiclePeriods,
                readings.Where(row => ownPeriodIds.Contains(row.OwnershipPeriodId)).ToArray(),
                assignments.Where(row => row.VehicleId == vehicle.Id).ToArray(), observations.Where(row => ownEventIds.Contains(row.DrivingEventId)).ToArray(),
                images.Where(row => row.VehicleId == vehicle.Id).Select(row => new RecycleImageReference(row.Id, row.Version)).ToArray(),
                deletedImages.Where(row => row.VehicleId == vehicle.Id).ToArray());
        }).ToArray();
    }

    private static IQueryable<T> Track<T>(IQueryable<T> query, bool tracked) where T : class => tracked ? query : query.AsNoTracking();

    public async Task<IReadOnlyList<LicensePlate>> ReadPlatesAsync(Guid userId, Guid[] plateIds, CancellationToken cancellationToken) =>
        await db.LicensePlates.AsNoTracking().Where(plate => plate.UserId == userId && plateIds.Contains(plate.Id)).ToArrayAsync(cancellationToken);

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new RecycleVersionConflictException();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_Vehicles_UserId_Vin" or "IX_OdometerReadings_OwnershipPeriodId_Kind" or "IX_PlateObservations_DrivingEventId_LicensePlateId" })
        {
            throw new RecycleVersionConflictException();
        }
    }
}
