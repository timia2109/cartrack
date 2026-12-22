using CarTrack.Application.History;
using CarTrack.Application.Plates;
using CarTrack.Application.Sharing;
using CarTrack.Domain.History;
using CarTrack.Domain.Images;
using CarTrack.Domain.Plates;
using CarTrack.Domain.Sharing;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence.Images;
using CarTrack.Infrastructure.Persistence.Plates;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Text.Json;

namespace CarTrack.Infrastructure.Persistence.Sharing;

internal sealed class PostgresSharingAcceptance(CarTrackDbContext db, HistoryCalendar calendar, TimeProvider clock) : ISharingAcceptance
{
    public async Task<Guid> AcceptOwnershipAsync(SharingInvitation invitation, CancellationToken cancellationToken)
    {
        var source = await db.Vehicles.SingleAsync(row => row.Id == invitation.VehicleId && row.UserId == invitation.SenderId &&
            row.PhysicalVehicleId == invitation.PhysicalVehicleId && row.DeletedAt == null, cancellationToken);
        if (await db.Vehicles.AnyAsync(row => row.UserId == invitation.RecipientId && row.DeletedAt == null &&
            row.PhysicalVehicleId == source.PhysicalVehicleId, cancellationToken))
            throw new SharingConflictException("sharing_already_linked");
        if (source.Vin is not null && await db.Vehicles.AnyAsync(row => row.UserId == invitation.RecipientId && row.DeletedAt == null && row.Vin == source.Vin,
            cancellationToken))
            throw new SharingConflictException("sharing_vehicle_conflict");
        var now = clock.GetUtcNow();
        var newVehicle = Vehicle.CreateSharedReference(invitation.RecipientId, source, now);
        var today = calendar.Today;
        var period = OwnershipPeriod.Create(invitation.RecipientId, newVehicle.Id, new OwnershipProfile
        {
            From = new HistoricalDate(today.Year, today.Month, today.Day), Status = OwnershipStatus.Current, Type = OwnershipType.Ownership,
        }, now);
        db.AddRange(newVehicle, period);
        try
        {
            await db.SaveWithoutReplicationAsync(cancellationToken);
            await SharedProjectionSynchronizer.CopyAsync(db, source, newVehicle, SharedProjectionSynchronizer.Resources.All, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new SharingConflictException("sharing_vehicle_conflict");
        }
        return newVehicle.Id;
    }

    public async Task<Guid> AcceptDriveAsync(SharingInvitation invitation, CancellationToken cancellationToken)
    {
        var stored = await db.DriveInvitationSnapshots.SingleOrDefaultAsync(row => row.InvitationId == invitation.Id, cancellationToken)
            ?? throw new SharingConflictException("sharing_source_changed");
        var snapshot = JsonSerializer.Deserialize<DriveSnapshotData>(stored.SnapshotJson)
            ?? throw new SharingConflictException("sharing_source_changed");
        var previous = await db.DrivingEvents.SingleAsync(row => row.Id == invitation.DrivingEventId && row.UserId == invitation.SenderId &&
            row.VehicleId == invitation.VehicleId && row.Version == invitation.DrivingEventVersion && row.DeletedAt == null, cancellationToken);
        var profile = snapshot.Profile;
        if (profile.Vin is not null)
        {
            var collision = await db.Vehicles.AsNoTracking().SingleOrDefaultAsync(row => row.UserId == invitation.RecipientId &&
                row.DeletedAt == null && row.Vin == profile.Vin, cancellationToken);
            if (collision is not null && collision.PhysicalVehicleId != invitation.PhysicalVehicleId)
                throw new SharingConflictException("sharing_vehicle_conflict");
            // Existing co-owners retain their own live VIN; the event-specific snapshot is a separate reference.
            if (collision is not null) profile = profile with { Vin = null };
        }
        var now = clock.GetUtcNow();
        var vehicle = Vehicle.Create(invitation.RecipientId, profile, now, confirmHistoricalVin: true);
        vehicle.MarkHistoricalSnapshot(now);
        db.Vehicles.Add(vehicle);
        if (snapshot.Technical is not null)
            db.VehicleTechnicalDetails.Add(VehicleTechnicalDetails.Create(vehicle.UserId, vehicle.Id, snapshot.Technical));
        var imageStore = new PostgresVehicleImageStore(db);
        foreach (var image in snapshot.Images)
        {
            VehicleImage copied;
            if (image.Attribution is null)
                copied = VehicleImage.CreateUpload(vehicle.UserId, vehicle.Id, image.Webp, image.Thumbnail, image.Width, image.Height, now);
            else
            {
                var publicImage = await imageStore.ResolvePublicAsync(PublicVehicleImageContent.Create(image.Webp, image.Thumbnail, image.Width, image.Height), cancellationToken);
                copied = VehicleImage.CreateWikimedia(vehicle.UserId, vehicle.Id, publicImage, image.Attribution, now);
            }
            copied.SetPrimary(image.IsPrimary);
            db.VehicleImages.Add(copied);
        }
        var links = await db.SharedDriveLinks.AsNoTracking().Where(row => row.DrivingEventId == previous.Id)
            .Select(row => row.PhysicalVehicleId).ToArrayAsync(cancellationToken);
        var oldPlateIds = await db.PlateObservations.AsNoTracking().Where(row => row.DrivingEventId == previous.Id)
            .Select(row => row.LicensePlateId).Distinct().ToArrayAsync(cancellationToken);
        var transferred = previous.TransferToDriver(vehicle.UserId, vehicle.Id, now);
        db.DrivingEvents.Remove(previous);
        try
        {
            await db.SaveWithoutReplicationAsync(cancellationToken);
            db.DrivingEvents.Add(transferred);
            db.SharedDriveLinks.AddRange(links.Append(invitation.PhysicalVehicleId).Distinct().Select(id => SharedDriveLink.Create(id, transferred.Id)));
            var plateStore = new PostgresPlateStore(db);
            var observed = new HashSet<Guid>();
            foreach (var plate in snapshot.Plates)
            {
                var resolved = await plateStore.ResolveAsync(vehicle.UserId, new PlateSelection(null, plate.CountryCode, plate.DisplayValue), cancellationToken);
                if (resolved is not null && observed.Add(resolved.Id))
                    db.PlateObservations.Add(PlateObservation.Create(vehicle.UserId, transferred.Id, resolved.Id, now));
            }
            db.DriveInvitationSnapshots.Remove(stored);
            await db.SaveWithoutReplicationAsync(cancellationToken);
            await db.LicensePlates.Where(row => row.UserId == invitation.SenderId && oldPlateIds.Contains(row.Id) &&
                !db.PlateAssignments.Any(assignment => assignment.LicensePlateId == row.Id) &&
                !db.PlateObservations.Any(observation => observation.LicensePlateId == row.Id)).ExecuteDeleteAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new SharingConflictException("sharing_vehicle_conflict");
        }
        return vehicle.Id;
    }
}
