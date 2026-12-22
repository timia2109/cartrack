using System.Text.Json;
using CarTrack.Application.History;
using CarTrack.Application.Sharing;
using CarTrack.Domain.History;
using CarTrack.Domain.Vehicles;
using CarTrack.Domain.Sharing;
using CarTrack.Infrastructure.Persistence.History;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Sharing;

internal sealed record HistoricalOwnershipDeparture(DateOnly Date, bool ConfirmProfile, Guid[] ImageIds);

internal static class SharedMembershipLifecycle
{
    internal static async Task ValidateOwnershipChangeAsync(CarTrackDbContext db, Vehicle member, DateOnly today, CancellationToken cancellationToken)
    {
        var periods = await db.OwnershipPeriods.Where(row => row.VehicleId == member.Id && row.UserId == member.UserId && row.DeletedAt == null)
            .ToArrayAsync(cancellationToken);
        var changes = db.ChangeTracker.Entries<OwnershipPeriod>().Where(entry => entry.Entity.VehicleId == member.Id).ToArray();
        if (periods.Concat(changes.Where(entry => entry.State == EntityState.Added).Select(entry => entry.Entity))
            .Any(period => period.DeletedAt is null && period.IsCurrentOn(today))) return;
        // A retroactive or undated end through a generic history edit cannot establish what the profile looked like then.
        if (changes.Any(entry => entry.State == EntityState.Modified && ((OwnershipPeriod)entry.OriginalValues.ToObject()).IsCurrentOn(today) &&
            (entry.Entity.DeletedAt is not null || entry.Entity.Until is not { Precision: HistoricalDatePrecision.Day } until || until.Earliest < today)))
            throw new SharingConflictException("shared_ownership_historical_confirmation_required");
    }

    public static async Task RefreshAsync(CarTrackDbContext db, Guid physicalId, DateOnly today, DateTimeOffset now, HistoryCalendar calendar, CancellationToken cancellationToken)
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
            await DetachAsync(db, member, now, calendar, cancellationToken);
    }

    internal static async Task DetachAsync(CarTrackDbContext db, Vehicle member, DateTimeOffset now, HistoryCalendar calendar, CancellationToken cancellationToken, HistoricalOwnershipDeparture? departure = null)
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
        var historicalReadings = departure is null ? legacy : legacy.Where(row => row.Date?.ToHistoricalDate().Latest <= departure.Date).ToArray();
        member.PhysicalIdentity.RetainLegacyOdometerReadings(JsonSerializer.Serialize(historicalReadings));
        db.VehicleOdometerMeasurements.AddRange(measurements.Where(row => departure is null || calendar.DateOf(row.MeasuredAt) <= departure.Date)
            .Select(row => row.CopyTo(member.PhysicalVehicleId)));
        var images = await db.VehicleImages.Where(row => row.VehicleId == member.Id && row.UserId == member.UserId).ToArrayAsync(cancellationToken);
        db.VehicleImages.RemoveRange(images.Where(row => row.DeletedAt != null || departure is not null && !departure.ImageIds.Contains(row.Id)));
        if (departure is { ConfirmProfile: false })
        {
            member.ChangeProfile(new VehicleProfile { ManufacturerName = member.ManufacturerName, ModelName = member.ModelName,
                Nickname = member.Nickname, Notes = member.Notes }, now);
            var technical = await db.VehicleTechnicalDetails.SingleOrDefaultAsync(row => row.VehicleId == member.Id && row.UserId == member.UserId, cancellationToken);
            if (technical is not null) db.VehicleTechnicalDetails.Remove(technical);
        }
        var assignments = await db.PlateAssignments.Where(row => row.VehicleId == member.Id && row.UserId == member.UserId).ToArrayAsync(cancellationToken);
        var discarded = assignments.Where(row => row.DeletedAt != null || departure is not null && row.ValidFrom.Latest > departure.Date).ToArray();
        if (departure is not null)
            foreach (var assignment in assignments.Except(discarded))
            {
                var profile = assignment.GetProfile();
                assignment.Change(profile with { ValidUntil = profile.ValidUntil?.Latest > departure.Date ? null : profile.ValidUntil,
                    IsPrimary = false }, now, assignment.GetTransition());
            }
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
