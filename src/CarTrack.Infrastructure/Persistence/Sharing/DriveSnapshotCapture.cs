using System.Text.Json;
using CarTrack.Application.Sharing;
using CarTrack.Domain.History;
using CarTrack.Domain.Images;
using CarTrack.Domain.Plates;
using CarTrack.Domain.Sharing;
using CarTrack.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Sharing;

internal sealed record DriveSnapshotData(VehicleProfile Profile, TechnicalProfile? Technical, SnapshotPlate[] Plates, SnapshotImage[] Images);
internal sealed record SnapshotPlate(string CountryCode, string DisplayValue);
internal sealed record SnapshotImage(byte[] Webp, byte[] Thumbnail, int Width, int Height, bool IsPrimary, WikimediaAttribution? Attribution);

internal static class DriveSnapshotCapture
{
    private const int MaximumSnapshotBytes = 40_000_000;

    public static async Task<DriveInvitationSnapshot> CaptureAsync(CarTrackDbContext db, SharingInvitation invitation,
        Vehicle vehicle, DrivingEvent drive, SharingInviteInput input, CancellationToken cancellationToken)
    {
        var imageIds = input.ImageIds?.Distinct().ToArray() ?? [];
        if (imageIds.Length > 20 || imageIds.Any(id => id == Guid.Empty) || !input.ConfirmHistoricalProfile && imageIds.Length > 0)
            throw new SharingConflictException("invalid_drive_snapshot_selection");
        var profile = input.ConfirmHistoricalProfile
            ? vehicle.GetProfile() with { Nickname = null, Notes = null }
            : new VehicleProfile { ManufacturerName = vehicle.ManufacturerName, ModelName = vehicle.ModelName };
        var technical = input.ConfirmHistoricalProfile ? (await db.VehicleTechnicalDetails.AsNoTracking()
            .SingleOrDefaultAsync(row => row.VehicleId == vehicle.Id && row.UserId == vehicle.UserId, cancellationToken))?.GetProfile() : null;
        var plates = await ReadPlatesAsync(db, vehicle, drive, cancellationToken);
        var images = await ReadImagesAsync(db, vehicle, imageIds, cancellationToken);
        var preview = new DriveSnapshotPreview(profile.ModelYear, profile.BuildYear, profile.Color, profile.Trim,
            technical?.PowerKw, technical?.DisplacementCc, plates.Select(plate => new SnapshotPlateSummary(plate.CountryCode, plate.DisplayValue)).ToArray(), images.Length);
        return DriveInvitationSnapshot.Create(invitation.Id, JsonSerializer.Serialize(new DriveSnapshotData(profile, technical, plates, images)),
            JsonSerializer.Serialize(preview));
    }

    private static async Task<SnapshotPlate[]> ReadPlatesAsync(CarTrackDbContext db, Vehicle vehicle, DrivingEvent drive, CancellationToken cancellationToken)
    {
        var observations = await (from observation in db.PlateObservations.AsNoTracking()
            join plate in db.LicensePlates.AsNoTracking() on observation.LicensePlateId equals plate.Id
            where observation.DrivingEventId == drive.Id && observation.UserId == vehicle.UserId && observation.DeletedAt == null
            select new SnapshotPlate(plate.CountryCode, plate.DisplayValue)).ToArrayAsync(cancellationToken);
        if (observations.Length > 0 || drive.Date is null) return observations;
        var rows = await (from assignment in db.PlateAssignments.AsNoTracking()
            join plate in db.LicensePlates.AsNoTracking() on assignment.LicensePlateId equals plate.Id
            where assignment.VehicleId == vehicle.Id && assignment.UserId == vehicle.UserId && assignment.DeletedAt == null
            select new { Assignment = assignment, Plate = plate }).ToArrayAsync(cancellationToken);
        var earliest = drive.Date.Earliest;
        var latest = (drive.EndDate ?? drive.Date).Latest;
        var candidates = rows.Where(row => row.Assignment.ValidFrom.Earliest <= latest &&
            (row.Assignment.ValidUntil is null || row.Assignment.ValidUntil.Latest >= earliest)).ToArray();
        if (candidates.Any(row => row.Assignment.IsPrimary)) candidates = candidates.Where(row => row.Assignment.IsPrimary).ToArray();
        if (candidates.Select(row => row.Plate.Id).Distinct().Count() != 1) return [];
        var confirmed = candidates.FirstOrDefault(row => row.Assignment.ValidFrom.Latest <= earliest &&
            (row.Assignment.ValidUntil is null || row.Assignment.ValidUntil.Earliest >= latest));
        return confirmed is null ? [] : [new SnapshotPlate(confirmed.Plate.CountryCode, confirmed.Plate.DisplayValue)];
    }

    private static async Task<SnapshotImage[]> ReadImagesAsync(CarTrackDbContext db, Vehicle vehicle, Guid[] ids, CancellationToken cancellationToken)
    {
        if (ids.Length == 0) return [];
        var images = await db.VehicleImages.AsNoTracking().Where(row => row.VehicleId == vehicle.Id && row.UserId == vehicle.UserId && row.DeletedAt == null && ids.Contains(row.Id))
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).ToArrayAsync(cancellationToken);
        if (images.Length != ids.Length) throw new SharingConflictException("invalid_drive_snapshot_selection");
        var contentIds = images.Where(row => row.PublicContentId.HasValue).Select(row => row.PublicContentId!.Value).Distinct().ToArray();
        var publicContent = await db.PublicVehicleImageContents.AsNoTracking().Where(row => contentIds.Contains(row.Id)).ToDictionaryAsync(row => row.Id, cancellationToken);
        var result = images.Select(image => image.Source == VehicleImageSource.Upload
            ? new SnapshotImage(image.PrivateWebp!, image.PrivateThumbnailWebp!, image.Width, image.Height, image.IsPrimary, null)
            : new SnapshotImage(publicContent[image.PublicContentId!.Value].Webp, publicContent[image.PublicContentId!.Value].ThumbnailWebp,
                image.Width, image.Height, image.IsPrimary, new WikimediaAttribution(image.SourceTitle!, image.SourceUrl!, image.Author!,
                    image.LicenseName!, image.LicenseUrl!, image.Credit, image.Changes!))).ToArray();
        if (result.Sum(image => (long)image.Webp.Length + image.Thumbnail.Length) > MaximumSnapshotBytes)
            throw new SharingConflictException("drive_snapshot_size_limit");
        return result;
    }
}
