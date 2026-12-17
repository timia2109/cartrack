using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace CarTrack.Infrastructure.Persistence;

public sealed class DatabaseMigrator(
    CarTrackDbContext db,
    IOptions<DatabaseOptions> options,
    ILogger<DatabaseMigrator> logger)
{
    public async Task MigrateAsync(CancellationToken cancellationToken)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();

        try
        {
            await PostgresAdvisoryLock.AcquireAsync(connection, PostgresAdvisoryLock.Schema,
                options.Value.MigrationLockTimeout, cancellationToken);

            var appliedMigrations = (await db.Database.GetAppliedMigrationsAsync(cancellationToken)).ToArray();
            var knownMigrations = db.Database.GetMigrations().ToArray();
            if (!appliedMigrations.SequenceEqual(knownMigrations.Take(appliedMigrations.Length)))
                throw new InvalidOperationException("The database schema is incompatible with this version of CarTrack.");

            logger.LogInformation("Checking CarTrack database migrations.");
            await db.Database.MigrateAsync(cancellationToken);
            logger.LogInformation("CarTrack database migrations are up to date.");
        }
        finally
        {
            try
            {
                await PostgresAdvisoryLock.ReleaseAsync(connection, PostgresAdvisoryLock.Schema);
            }
            finally
            {
                await db.Database.CloseConnectionAsync();
            }
        }
    }
}
