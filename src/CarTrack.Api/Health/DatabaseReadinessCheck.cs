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

            var tables = await db.Database.SqlQueryRaw<string>(
                "SELECT tablename::text AS \"Value\" FROM pg_catalog.pg_tables WHERE schemaname = 'public'")
                .ToListAsync(cancellationToken);
            var expectedTables = db.Model.GetEntityTypes().Select(entity => entity.GetTableName());
            return expectedTables.All(table => table is null || tables.Contains(table))
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy();
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy();
        }
    }
}
