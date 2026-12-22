using System.Data;
using CarTrack.Application.Images;
using CarTrack.Domain.Images;
using CarTrack.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Images;

internal sealed class PostgresVehicleImageStore(CarTrackDbContext db, TimeProvider? clock = null) : IVehicleImageStore
{
    public Task<Vehicle?> FindActiveVehicleAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken) =>
        db.Vehicles.AsNoTracking().SingleOrDefaultAsync(vehicle => vehicle.UserId == userId && vehicle.Id == vehicleId && vehicle.DeletedAt == null, cancellationToken);

    public async Task<IReadOnlyList<VehicleImageInfo>?> ReadAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken)
    {
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken) : null;
        if (!await db.Vehicles.AnyAsync(vehicle => vehicle.UserId == userId && vehicle.Id == vehicleId && vehicle.DeletedAt == null, cancellationToken)) return null;
        var images = await ActiveImages(userId, vehicleId).AsNoTracking().Select(image => new VehicleImageInfo(image.Id, image.VehicleId, image.Version, image.Source,
            image.IsPrimary, image.CreatedAt, image.Width, image.Height, image.SourceTitle, image.SourceUrl, image.Author, image.LicenseName, image.LicenseUrl,
            image.Credit, image.Changes)).ToArrayAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return images;
    }

    public async Task<byte[]?> ReadContentAsync(Guid userId, Guid vehicleId, Guid imageId, bool thumbnail, CancellationToken cancellationToken)
    {
        var result = await (from image in ActiveImages(userId, vehicleId).AsNoTracking()
            join content in db.PublicVehicleImageContents.AsNoTracking() on image.PublicContentId equals content.Id into publicContent
            from shared in publicContent.DefaultIfEmpty()
            where image.Id == imageId
            select image.Source == VehicleImageSource.Upload ? (thumbnail ? image.PrivateThumbnailWebp : image.PrivateWebp) :
                (thumbnail ? shared.ThumbnailWebp : shared.Webp)).SingleOrDefaultAsync(cancellationToken);
        return result;
    }

    public Task<int> CountAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken) =>
        ActiveImages(userId, vehicleId).CountAsync(cancellationToken);

    public Task<VehicleImage?> FindAsync(Guid userId, Guid vehicleId, Guid imageId, CancellationToken cancellationToken) =>
        ActiveImages(userId, vehicleId).SingleOrDefaultAsync(image => image.Id == imageId, cancellationToken);

    public async Task ClearPrimaryAsync(Guid userId, Guid vehicleId, Guid exceptId, CancellationToken cancellationToken)
    {
        var version = Guid.CreateVersion7();
        await ActiveImages(userId, vehicleId).Where(image => image.Id != exceptId && image.IsPrimary)
            .ExecuteUpdateAsync(setters => setters.SetProperty(image => image.IsPrimary, false).SetProperty(image => image.Version, version), cancellationToken);
    }

    public async Task<PublicVehicleImageContent> ResolvePublicAsync(PublicVehicleImageContent image, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("Public image resolution requires the vehicle write transaction.");
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO public."PublicVehicleImageContents" ("Id", "ContentHash", "Webp", "ThumbnailWebp", "Width", "Height")
                VALUES ({image.Id}, {image.ContentHash}, {image.Webp}, {image.ThumbnailWebp}, {image.Width}, {image.Height})
                ON CONFLICT ("ContentHash") DO NOTHING
                """, cancellationToken);
            var resolved = await db.PublicVehicleImageContents.FromSqlInterpolated($"""
                SELECT * FROM public."PublicVehicleImageContents" WHERE "ContentHash" = {image.ContentHash} FOR UPDATE
                """).AsNoTracking().SingleOrDefaultAsync(cancellationToken);
            if (resolved is not null) return resolved;
        }
        throw new VehicleImageException("image_version_conflict");
    }

    public void Add(VehicleImage image) => db.VehicleImages.Add(image);

    public async Task RemoveAsync(VehicleImage image, CancellationToken cancellationToken)
    {
        var physicalId = await db.Vehicles.Where(row => row.Id == image.VehicleId).Select(row => row.PhysicalVehicleId).SingleAsync(cancellationToken);
        if (await db.Vehicles.AnyAsync(row => row.PhysicalVehicleId == physicalId && row.Id != image.VehicleId && row.DeletedAt == null, cancellationToken))
        {
            image.Delete(Guid.CreateVersion7(), (clock ?? TimeProvider.System).GetUtcNow());
            await SaveAsync(cancellationToken);
            return;
        }
        if (image.PublicContentId is { } contentId) await PublicImageContentLocks.LockAsync(db, [contentId], cancellationToken);
        db.VehicleImages.Remove(image);
        await SaveAsync(cancellationToken);
        if (image.PublicContentId is { } id) await PublicImageContentLocks.RemoveOrphansAsync(db, [id], cancellationToken);
    }

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new VehicleImageException("image_version_conflict"); }
    }

    private IQueryable<VehicleImage> ActiveImages(Guid userId, Guid vehicleId) => db.VehicleImages.Where(image => image.UserId == userId && image.VehicleId == vehicleId && image.DeletedAt == null &&
        db.Vehicles.Any(vehicle => vehicle.Id == vehicleId && vehicle.UserId == userId && vehicle.DeletedAt == null));
}
