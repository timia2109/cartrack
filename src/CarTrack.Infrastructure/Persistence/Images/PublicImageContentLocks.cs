using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Images;

internal static class PublicImageContentLocks
{
    public static async Task LockAsync(CarTrackDbContext db, IEnumerable<Guid> contentIds, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Public image content locks require a transaction.");
        foreach (var id in contentIds.Distinct().Order())
        {
            _ = await db.PublicVehicleImageContents.FromSqlInterpolated($"""
                SELECT * FROM public."PublicVehicleImageContents" WHERE "Id" = {id} FOR UPDATE
                """).AsNoTracking().Select(content => content.Id).SingleOrDefaultAsync(cancellationToken);
        }
    }

    public static Task<int> RemoveOrphansAsync(CarTrackDbContext db, Guid[] contentIds, CancellationToken cancellationToken) =>
        db.PublicVehicleImageContents.Where(content => contentIds.Contains(content.Id) &&
            !db.VehicleImages.Any(image => image.PublicContentId == content.Id)).ExecuteDeleteAsync(cancellationToken);
}
