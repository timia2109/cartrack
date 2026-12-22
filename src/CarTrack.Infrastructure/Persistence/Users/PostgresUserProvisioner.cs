using CarTrack.Application.Users;
using CarTrack.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Users;

internal sealed class PostgresUserProvisioner(CarTrackDbContext db) : IUserProvisioner
{
    public async Task<CarTrackUser> ProvisionAsync(
        string issuer,
        string subject,
        string? displayName,
        DateTimeOffset loginTime,
        CancellationToken cancellationToken,
        string? userName = null)
    {
        var user = CarTrackUser.Create(issuer, subject, displayName, loginTime, userName);

        // The unique identity index arbitrates concurrent first logins.
        // Personal preferences are never part of a login update.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO public."Users" ("Id", "Issuer", "Subject", "DisplayName", "UserName", "CreatedAt", "LastLoginAt")
            VALUES ({user.Id}, {user.Issuer}, {user.Subject}, {user.DisplayName}, {user.UserName}, {user.CreatedAt}, {user.LastLoginAt})
            ON CONFLICT ("Issuer", "Subject") DO UPDATE SET
                "DisplayName" = CASE WHEN EXCLUDED."LastLoginAt" >= "Users"."LastLoginAt"
                                     THEN EXCLUDED."DisplayName" ELSE "Users"."DisplayName" END,
                "UserName" = CASE WHEN EXCLUDED."LastLoginAt" >= "Users"."LastLoginAt"
                                  THEN EXCLUDED."UserName" ELSE "Users"."UserName" END,
                "LastLoginAt" = GREATEST("Users"."LastLoginAt", EXCLUDED."LastLoginAt")
            """, cancellationToken);

        return await db.Users.AsNoTracking().SingleAsync(
            existing => existing.Issuer == issuer && existing.Subject == subject,
            cancellationToken);
    }
}
