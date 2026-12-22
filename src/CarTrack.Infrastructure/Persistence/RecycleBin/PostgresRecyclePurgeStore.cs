using CarTrack.Application.RecycleBin;
using CarTrack.Infrastructure.Persistence.Images;
using CarTrack.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.RecycleBin;

internal sealed class PostgresRecyclePurgeStore(CarTrackDbContext db, IRecycleBinStore store) : IRecyclePurgeStore
{
    public async Task<IReadOnlyList<ExpiredRecycleEntry>> ReadExpiredAsync(DateTimeOffset cutoff, int limit, CancellationToken cancellationToken)
    {
        var vehicles = db.Vehicles.AsNoTracking();
        var events = db.DrivingEvents.AsNoTracking();
        var periods = db.OwnershipPeriods.AsNoTracking();
        var roots = vehicles.Where(row => row.DeletedAt <= cutoff).Select(row => new ExpiredRecycleEntry { UserId = row.UserId, VehicleId = row.Id, Kind = RecycleKind.Vehicle, Id = row.Id, Version = row.Version, DeletedAt = row.DeletedAt!.Value });
        var drives = from row in events join vehicle in vehicles on row.VehicleId equals vehicle.Id
            where row.DeletedAt <= cutoff && row.DeletionOperationId != vehicle.DeletionOperationId
            select new ExpiredRecycleEntry { UserId = row.UserId, VehicleId = row.VehicleId, Kind = RecycleKind.DrivingEvent, Id = row.Id, Version = row.Version, DeletedAt = row.DeletedAt!.Value };
        var ownership = from row in periods join vehicle in vehicles on row.VehicleId equals vehicle.Id
            where row.DeletedAt <= cutoff && row.DeletionOperationId != vehicle.DeletionOperationId
            select new ExpiredRecycleEntry { UserId = row.UserId, VehicleId = row.VehicleId, Kind = RecycleKind.OwnershipPeriod, Id = row.Id, Version = row.Version, DeletedAt = row.DeletedAt!.Value };
        var readings = from row in db.OdometerReadings.AsNoTracking() join period in periods on row.OwnershipPeriodId equals period.Id
            where row.DeletedAt <= cutoff && row.DeletionOperationId != period.DeletionOperationId
            select new ExpiredRecycleEntry { UserId = row.UserId, VehicleId = period.VehicleId, Kind = RecycleKind.OdometerReading, Id = row.Id, Version = row.Version, DeletedAt = row.DeletedAt!.Value };
        var assignments = from row in db.PlateAssignments.AsNoTracking() join vehicle in vehicles on row.VehicleId equals vehicle.Id
            where row.DeletedAt <= cutoff && row.DeletionOperationId != vehicle.DeletionOperationId
            select new ExpiredRecycleEntry { UserId = row.UserId, VehicleId = row.VehicleId, Kind = RecycleKind.PlateAssignment, Id = row.Id, Version = row.Version, DeletedAt = row.DeletedAt!.Value };
        var observations = from row in db.PlateObservations.AsNoTracking() join entry in events on row.DrivingEventId equals entry.Id
            where row.DeletedAt <= cutoff && row.DeletionOperationId != entry.DeletionOperationId
            select new ExpiredRecycleEntry { UserId = row.UserId, VehicleId = entry.VehicleId, Kind = RecycleKind.PlateObservation, Id = row.Id, Version = row.Version, DeletedAt = row.DeletedAt!.Value };
        var images = from row in db.VehicleImages.AsNoTracking() join vehicle in vehicles on row.VehicleId equals vehicle.Id
            where row.DeletedAt <= cutoff && row.DeletionOperationId != vehicle.DeletionOperationId
            select new ExpiredRecycleEntry { UserId = row.UserId, VehicleId = row.VehicleId, Kind = RecycleKind.VehicleImage, Id = row.Id, Version = row.Version, DeletedAt = row.DeletedAt!.Value };
        return await roots.Concat(images).Concat(drives).Concat(ownership).Concat(readings).Concat(assignments).Concat(observations)
            .OrderBy(row => row.DeletedAt).ThenBy(row => row.Kind).ThenBy(row => row.Id).Take(limit).ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> ReadReferencingPlateIdsAsync(Guid userId, Guid[] assignmentIds, CancellationToken cancellationToken) =>
        await db.PlateAssignments.AsNoTracking().Where(row => row.UserId == userId && row.TransitionFromAssignmentId.HasValue &&
            assignmentIds.Contains(row.TransitionFromAssignmentId.Value)).Select(row => row.LicensePlateId).Distinct().ToArrayAsync(cancellationToken);

    public async Task RemoveAsync(Guid userId, RecycleNode root, IReadOnlyList<RecycleNode> nodes, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (root.Entry.UserId != userId || nodes.Any(node => node.Entry.UserId != userId))
            throw new InvalidOperationException("Recycle bin ownership mismatch.");
        Guid[] publicContentIds = root.Kind is RecycleKind.Vehicle or RecycleKind.VehicleImage ? await db.VehicleImages.Where(image => image.UserId == userId && (root.Kind == RecycleKind.Vehicle ? image.VehicleId == root.Entry.Id : image.Id == root.Entry.Id) && image.PublicContentId.HasValue)
            .Select(image => image.PublicContentId!.Value).Distinct().ToArrayAsync(cancellationToken) : [];
        await PublicImageContentLocks.LockAsync(db, publicContentIds, cancellationToken);
        var periodIds = nodes.Where(node => node.Kind == RecycleKind.OwnershipPeriod).Select(node => node.Entry.Id).ToArray();
        var assignmentIds = nodes.Where(node => node.Kind == RecycleKind.PlateAssignment).Select(node => node.Entry.Id).ToArray();
        var ownershipSuccessors = await db.OwnershipPeriods.Where(row => row.UserId == userId && row.TransitionFromPeriodId.HasValue &&
            periodIds.Contains(row.TransitionFromPeriodId.Value)).ToArrayAsync(cancellationToken);
        var assignmentSuccessors = await db.PlateAssignments.Where(row => row.UserId == userId && row.TransitionFromAssignmentId.HasValue &&
            assignmentIds.Contains(row.TransitionFromAssignmentId.Value)).ToArrayAsync(cancellationToken);
        foreach (var successor in ownershipSuccessors)
            successor.ClearTransitionReference(now);
        foreach (var successor in assignmentSuccessors)
            successor.ClearTransitionReference(now);
        await store.SaveAsync(cancellationToken);
        db.Remove((object)root.Entry);
        await store.SaveAsync(cancellationToken);
        if (root.Entry is Vehicle vehicle)
            await db.PhysicalVehicles.Where(physical => physical.Id == vehicle.PhysicalVehicleId &&
                !db.Vehicles.Any(reference => reference.PhysicalVehicleId == physical.Id)).ExecuteDeleteAsync(cancellationToken);
        if (publicContentIds.Length > 0)
            await PublicImageContentLocks.RemoveOrphansAsync(db, publicContentIds, cancellationToken);
        var plateIds = nodes.Where(node => node.PlateId.HasValue).Select(node => node.PlateId!.Value).Distinct().ToArray();
        await db.LicensePlates.Where(plate => plate.UserId == userId && plateIds.Contains(plate.Id) &&
            !db.PlateAssignments.Any(row => row.LicensePlateId == plate.Id) && !db.PlateObservations.Any(row => row.LicensePlateId == plate.Id))
            .ExecuteDeleteAsync(cancellationToken);
    }
}
