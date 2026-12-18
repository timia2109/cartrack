using CarTrack.Application.Users;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Users;

internal sealed class PostgresUserCatalogTypePreferences(CarTrackDbContext db) : IUserCatalogTypePreferences
{
    // MeterApp's verified IDs for Motorcycle, Passenger Car, Truck and Multipurpose Passenger Vehicle (MPV).
    private static readonly long[] DefaultEnabledTypes = [1, 2, 3, 7];

    public async Task<IReadOnlyList<CatalogVehicleTypePreference>> ReadAsync(Guid userId, string provider, CancellationToken cancellationToken) =>
        await (from type in db.CatalogVehicleTypes.AsNoTracking()
            join setting in db.UserCatalogVehicleTypePreferences.AsNoTracking().Where(setting => setting.UserId == userId)
                on type.Id equals setting.CatalogVehicleTypeId into settings
            from preference in settings.DefaultIfEmpty()
            where type.Provider == provider && type.IsActive
            orderby type.Name, type.Id
            select new CatalogVehicleTypePreference(type.Id, type.ExternalId, type.Name,
                preference == null ? DefaultEnabledTypes.Contains(type.ExternalId) : preference.Enabled))
            .ToArrayAsync(cancellationToken);

    public async Task<bool> SetAsync(Guid userId, string provider, Guid vehicleTypeId, bool enabled, CancellationToken cancellationToken)
    {
        // A single atomic upsert handles first changes from concurrent sessions and preserves all other settings.
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO public."UserCatalogVehicleTypePreferences" ("UserId", "CatalogVehicleTypeId", "Enabled")
            SELECT owner."Id", type."Id", {enabled}
            FROM public."Users" AS owner
            CROSS JOIN public."CatalogVehicleTypes" AS type
            WHERE owner."Id" = {userId} AND type."Id" = {vehicleTypeId} AND type."Provider" = {provider} AND type."IsActive"
            ON CONFLICT ("UserId", "CatalogVehicleTypeId") DO UPDATE SET "Enabled" = EXCLUDED."Enabled"
            """, cancellationToken);
        return changed == 1;
    }
}
