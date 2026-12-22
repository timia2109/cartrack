using CarTrack.Application.History;
using CarTrack.Application.Plates;
using CarTrack.Application.RecycleBin;
using CarTrack.Application.Sharing;
using CarTrack.Domain.History;
using CarTrack.Domain.Images;
using CarTrack.Domain.Plates;
using CarTrack.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace CarTrack.Infrastructure.Persistence.Sharing;

// A physical group owns the logical shared state. Its personal projections keep the existing private
// identifiers and composite foreign keys, including account-specific plate identities and recycle data.
internal static class SharedProjectionSynchronizer
{
    [Flags]
    internal enum Resources { None = 0, Profile = 1, Details = 2, Images = 4, Plates = 8, Ownership = 16, All = Profile | Details | Images | Plates }
    internal sealed record ChangeSet(Vehicle Source, Vehicle[] OtherMembers, Resources Resources);

    internal static async Task<ChangeSet[]> CollectAsync(CarTrackDbContext db, CancellationToken cancellationToken)
    {
        var changes = db.ChangeTracker.Entries().Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(ResourceChange).Where(change => change.Id != Guid.Empty).GroupBy(change => change.Id)
            .ToDictionary(group => group.Key, group => group.Aggregate(Resources.None, (flags, change) => flags | change.Resource));
        if (changes.Count == 0) return [];
        var ids = changes.Keys.ToArray();
        var sources = await db.Vehicles.Where(vehicle => ids.Contains(vehicle.Id)).ToArrayAsync(cancellationToken);
        var sets = new List<ChangeSet>();
        foreach (var source in sources)
        {
            if (source.IsHistoricalSnapshot && changes[source.Id].HasFlag(Resources.Plates) &&
                source.DeletedAt is null && !db.Entry(source).Property(vehicle => vehicle.DeletedAt).IsModified)
                throw new SharingConflictException("historical_vehicle_readonly");
            var others = await db.Vehicles.Where(vehicle => vehicle.PhysicalVehicleId == source.PhysicalVehicleId && vehicle.Id != source.Id && vehicle.DeletedAt == null)
                .OrderBy(vehicle => vehicle.Id).ToArrayAsync(cancellationToken);
            if (others.Length == 0) continue;
            if (db.Database.CurrentTransaction is null)
                throw new InvalidOperationException("Shared vehicle updates require the physical vehicle transaction.");
            if (source.DeletedAt is not null || db.Entry(source).State == EntityState.Deleted)
                throw new RecycleVersionConflictException();
            if (others.Any(other => changes.ContainsKey(other.Id)))
                throw new SharingConflictException("shared_vehicle_concurrent_change");
            sets.Add(new ChangeSet(source, others, changes[source.Id]));
        }
        return sets.ToArray();
    }

    private static (Guid Id, Resources Resource) ResourceChange(EntityEntry entry) => entry.Entity switch
    {
        Vehicle vehicle when entry.State != EntityState.Added => (vehicle.Id, Resources.Profile),
        VehicleTechnicalDetails details => (details.VehicleId, Resources.Details),
        VehicleImage image => (image.VehicleId, Resources.Images),
        PlateAssignment assignment => (assignment.VehicleId, Resources.Plates),
        OwnershipPeriod period => (period.VehicleId, Resources.Ownership),
        _ => (Guid.Empty, Resources.None),
    };

    internal static async Task SynchronizeAsync(CarTrackDbContext db, ChangeSet set, CancellationToken cancellationToken)
    {
        foreach (var member in set.OtherMembers)
            await CopyAsync(db, set.Source, member, set.Resources, cancellationToken);
    }

    internal static async Task CopyAsync(CarTrackDbContext db, Vehicle source, Vehicle target, Resources resources, CancellationToken cancellationToken)
    {
        if (resources.HasFlag(Resources.Profile)) target.SynchronizeSharedProfile(source);
        if (resources.HasFlag(Resources.Details))
        {
            var sourceDetails = await db.VehicleTechnicalDetails.AsNoTracking().SingleOrDefaultAsync(row => row.VehicleId == source.Id, cancellationToken);
            var targetDetails = await db.VehicleTechnicalDetails.SingleOrDefaultAsync(row => row.VehicleId == target.Id, cancellationToken);
            if (sourceDetails is not null)
            {
                if (targetDetails is null) db.VehicleTechnicalDetails.Add(VehicleTechnicalDetails.Create(target.UserId, target.Id, sourceDetails.GetProfile()));
                else targetDetails.Change(sourceDetails.GetProfile());
            }
            else if (targetDetails is not null) db.VehicleTechnicalDetails.Remove(targetDetails);
        }
        if (resources.HasFlag(Resources.Images)) await SynchronizeImagesAsync(db, source, target, cancellationToken);
        if (resources.HasFlag(Resources.Plates)) await SynchronizeAssignmentsAsync(db, source, target, cancellationToken);
        await db.SaveWithoutReplicationAsync(cancellationToken);
    }

    private static async Task SynchronizeImagesAsync(CarTrackDbContext db, Vehicle source, Vehicle target, CancellationToken cancellationToken)
    {
        var originals = await db.VehicleImages.AsNoTracking().Where(row => row.VehicleId == source.Id).ToArrayAsync(cancellationToken);
        var copies = await db.VehicleImages.Where(row => row.VehicleId == target.Id).ToDictionaryAsync(row => row.SharedImageId, cancellationToken);
        var primary = originals.SingleOrDefault(image => image.IsPrimary)?.SharedImageId;
        foreach (var copy in copies.Values.Where(row => row.IsPrimary && row.SharedImageId != primary)) copy.SetPrimary(false);
        await db.SaveWithoutReplicationAsync(cancellationToken);
        foreach (var original in originals)
        {
            if (copies.Remove(original.SharedImageId, out var copy)) copy.SynchronizeFrom(original);
            else db.VehicleImages.Add(original.CopyTo(target.UserId, target.Id));
        }
        db.VehicleImages.RemoveRange(copies.Values);
    }

    private static async Task SynchronizeAssignmentsAsync(CarTrackDbContext db, Vehicle source, Vehicle target, CancellationToken cancellationToken)
    {
        var originals = await (from assignment in db.PlateAssignments.AsNoTracking()
            join plate in db.LicensePlates.AsNoTracking() on assignment.LicensePlateId equals plate.Id
            where assignment.VehicleId == source.Id && assignment.UserId == source.UserId
            select new { Assignment = assignment, Plate = plate }).ToArrayAsync(cancellationToken);
        var copies = await db.PlateAssignments.Where(row => row.VehicleId == target.Id && row.UserId == target.UserId)
            .ToDictionaryAsync(row => row.SharedAssignmentId, cancellationToken);
        var targetPlateIds = copies.Values.Select(row => row.LicensePlateId).Distinct().ToArray();
        var targetPlates = await db.LicensePlates.AsNoTracking().Where(row => targetPlateIds.Contains(row.Id) && row.UserId == target.UserId)
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var plateStore = new Plates.PostgresPlateStore(db);
        var mapped = new Dictionary<Guid, LicensePlate>();
        var assignments = new Dictionary<Guid, (PlateAssignment Source, PlateAssignment Target, Guid PlateId)>();
        foreach (var original in originals.OrderBy(row => row.Assignment.Id))
        {
            var sourceAssignment = original.Assignment;
            copies.Remove(sourceAssignment.SharedAssignmentId, out var copy);
            if (!mapped.TryGetValue(original.Plate.Id, out var targetPlate))
            {
                if (copy is not null && targetPlates.TryGetValue(copy.LicensePlateId, out var previous) &&
                    previous.CountryCode == original.Plate.CountryCode && previous.NormalizedValue == original.Plate.NormalizedValue &&
                    previous.CanonicalValue == original.Plate.CanonicalValue)
                    targetPlate = previous;
                else
                    targetPlate = await plateStore.ResolveAsync(target.UserId, new PlateSelection(null, original.Plate.CountryCode, original.Plate.DisplayValue), cancellationToken)
                        ?? throw new SharingConflictException("shared_plate_conflict");
                mapped.Add(original.Plate.Id, targetPlate);
            }
            if (copy is null)
            {
                copy = sourceAssignment.CopyTo(target.UserId, target.Id, targetPlate.Id);
                db.PlateAssignments.Add(copy);
            }
            assignments.Add(sourceAssignment.Id, (sourceAssignment, copy, targetPlate.Id));
        }
        if (!await plateStore.LockPlatesAsync(target.UserId, mapped.Values.Select(row => row.Id).Distinct().ToArray(), cancellationToken))
            throw new SharingConflictException("shared_plate_conflict");
        var competing = await plateStore.LoadPlateAssignmentsAsync(target.UserId, mapped.Values.Select(row => row.Id).Distinct().ToArray(), cancellationToken);
        foreach (var row in assignments.Values)
        {
            if (row.Source.DeletedAt is null && competing.Any(other => other.VehicleId != target.Id && other.LicensePlateId == row.PlateId &&
                row.Source.GetInterval().OverlapWith(other.GetInterval()) == DateIntervalOverlap.Definite))
                throw new SharingConflictException("shared_plate_conflict");
            PlateTransition? transition = null;
            if (row.Source.GetTransition() is { } original && assignments.TryGetValue(original.PreviousAssignmentId, out var preceding))
                transition = new PlateTransition(preceding.Target.Id, original.Day);
            row.Target.SynchronizeFrom(row.Source, row.PlateId, transition);
        }
        var removedIds = copies.Values.Select(row => row.Id).ToArray();
        if (removedIds.Length > 0)
        {
            var successors = await db.PlateAssignments.Where(row => row.UserId == target.UserId && row.TransitionFromAssignmentId.HasValue &&
                removedIds.Contains(row.TransitionFromAssignmentId.Value)).ToArrayAsync(cancellationToken);
            foreach (var successor in successors) successor.ClearTransitionReference(DateTimeOffset.UtcNow);
            await db.SaveWithoutReplicationAsync(cancellationToken);
            db.PlateAssignments.RemoveRange(copies.Values);
        }
    }
}
