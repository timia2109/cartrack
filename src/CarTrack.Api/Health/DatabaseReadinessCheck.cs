using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CarTrack.Api.Health;

internal sealed class DatabaseReadinessCheck(CarTrackDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var appliedMigrations = await db.Database.GetAppliedMigrationsAsync(cancellationToken);
            if (!appliedMigrations.SequenceEqual(db.Database.GetMigrations()))
                return HealthCheckResult.Unhealthy();

            await db.DataProtectionKeys.AnyAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy();
        }
    }
}
