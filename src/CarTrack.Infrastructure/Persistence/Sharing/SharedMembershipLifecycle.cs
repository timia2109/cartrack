using System.Text.Json;
using CarTrack.Application.History;
using CarTrack.Domain.Vehicles;
using CarTrack.Domain.Sharing;
using CarTrack.Infrastructure.Persistence.History;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Sharing;

internal static class SharedMembershipLifecycle
{
    public static async Task RefreshAsync(CarTrackDbContext db, Guid physicalId, DateOnly today, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var members = await db.Vehicles.Where(row => row.PhysicalVehicleId == physicalId && row.DeletedAt == null)
            .OrderBy(row => row.Id).ToArrayAsync(cancellationToken);
        if (members.Length < 2) return;
        var ids = members.Select(row => row.Id).ToArray();
        var periods = await db.OwnershipPeriods.AsNoTracking().Where(period => ids.Contains(period.VehicleId) && period.DeletedAt == null)
            .ToArrayAsync(cancellationToken);
        var due = members.Where(member => !periods.Any(period => period.VehicleId == member.Id && period.IsCurrentOn(today))).ToArray();
        // If every membership ends at once, keep one final independent physical reference.
        foreach (var member in due.Take(members.Length - 1))
            await DetachAsync(db, member, now, cancellationToken);
    }

    private static async Task DetachAsync(CarTrackDbContext db, Vehicle member, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var physical = await db.PhysicalVehicles.SingleAsync(row => row.Id == member.PhysicalVehicleId, cancellationToken);
        var points = await new PostgresVehicleOdometerStore(db).ReadAsync(member.UserId, member.Id, cancellationToken)
            ?? throw new InvalidOperationException("The membership disappeared during detachment.");
        var legacy = points.Where(row => row.MeasuredAt is null).ToArray();
        var departingLegacyIds = await (from reading in db.OdometerReadings.AsNoTracking()
            join period in db.OwnershipPeriods.AsNoTracking() on reading.OwnershipPeriodId equals period.Id
            where period.VehicleId == member.Id && reading.DeletedAt == null && period.DeletedAt == null
            select reading.Id).ToArrayAsync(cancellationToken);
        var retained = physical.RetainedLegacyOdometerJson is { } json ? JsonSerializer.Deserialize<VehicleOdometerPoint[]>(json) ?? [] : [];
        physical.RetainLegacyOdometerReadings(JsonSerializer.Serialize(retained.Concat(legacy.Where(row => departingLegacyIds.Contains(row.Id))).DistinctBy(row => row.Id)));
        var measurements = await db.VehicleOdometerMeasurements.AsNoTracking().Where(row => row.PhysicalVehicleId == physical.Id).ToArrayAsync(cancellationToken);
        var drives = await db.DrivingEvents.AsNoTracking().Where(row => row.VehicleId == member.Id && row.UserId == member.UserId)
            .Select(row => row.Id).ToArrayAsync(cancellationToken);
        var linked = await db.SharedDriveLinks.AsNoTracking().Where(row => row.PhysicalVehicleId == physical.Id && drives.Contains(row.DrivingEventId))
            .Select(row => row.DrivingEventId).ToArrayAsync(cancellationToken);
        db.SharedDriveLinks.AddRange(drives.Except(linked).Select(id => SharedDriveLink.Create(physical.Id, id)));
        member.DetachPhysicalIdentity(now);
        db.PhysicalVehicles.Add(member.PhysicalIdentity);
        member.PhysicalIdentity.RetainLegacyOdometerReadings(JsonSerializer.Serialize(legacy));
        db.VehicleOdometerMeasurements.AddRange(measurements.Select(row => row.CopyTo(member.PhysicalVehicleId)));
        var deletedImages = await db.VehicleImages.Where(row => row.VehicleId == member.Id && row.UserId == member.UserId && row.DeletedAt != null).ToArrayAsync(cancellationToken);
        db.VehicleImages.RemoveRange(deletedImages);
        var discarded = await db.PlateAssignments.Where(row => row.VehicleId == member.Id && row.UserId == member.UserId && row.DeletedAt != null)
            .ToArrayAsync(cancellationToken);
        var discardedIds = discarded.Select(row => row.Id).ToArray();
        if (discardedIds.Length > 0)
        {
            var successors = await db.PlateAssignments.Where(row => row.UserId == member.UserId && row.TransitionFromAssignmentId.HasValue &&
                discardedIds.Contains(row.TransitionFromAssignmentId.Value)).ToArrayAsync(cancellationToken);
            foreach (var successor in successors) successor.ClearTransitionReference(now);
            await db.SaveWithoutReplicationAsync(cancellationToken);
            db.PlateAssignments.RemoveRange(discarded);
        }
        await db.SaveWithoutReplicationAsync(cancellationToken);
    }
}
