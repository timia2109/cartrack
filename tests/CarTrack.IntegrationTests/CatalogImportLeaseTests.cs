using System.Net;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class CatalogImportLeaseTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task DownloadPhaseExcludesOtherImportsButAllowsAHostToApplyPendingMigrations()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var importDb = CreateContext(connectionString);
        await importDb.GetService<IMigrator>().MigrateAsync(importDb.Database.GetMigrations().First(), CancellationToken);
        await using var lease = new CatalogImportLease(importDb);
        Assert.True(await lease.TryAcquireAsync(CancellationToken));

        await using var secondDb = CreateContext(connectionString);
        await using var secondLease = new CatalogImportLease(secondDb);
        Assert.False(await secondLease.TryAcquireAsync(CancellationToken));

        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready", CancellationToken)).StatusCode);
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        lease.EnsureDatabasePhase();

        await lease.DisposeAsync();
        Assert.True(await secondLease.TryAcquireAsync(CancellationToken));
        Assert.True(await secondLease.TryEnterDatabasePhaseAsync(CancellationToken));
    }

    [Fact]
    public async Task ImportDatabasePhasePreventsStartupMigrationUntilBothLocksAreReleased()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var db = CreateContext(connectionString);
        await db.Database.MigrateAsync(CancellationToken);
        await using var lease = new CatalogImportLease(db);
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));

        await using var blockedHost = CarTrackTestHost.Create(connectionString, "00:00:00.300");
        var failure = Assert.ThrowsAny<Exception>(() => blockedHost.CreateClient());
        Assert.Contains("database schema lock", failure.ToString(), StringComparison.OrdinalIgnoreCase);

        await lease.DisposeAsync();
        await using var nextHost = CarTrackTestHost.Create(connectionString);
        using var client = nextHost.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready", CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task OccupiedSchemaLockSkipsTheDatabasePhaseWithoutSacrificingTheImportLock()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var db = CreateContext(connectionString);
        await db.Database.MigrateAsync(CancellationToken);
        await using var migration = new NpgsqlConnection(connectionString);
        await migration.OpenAsync(CancellationToken);
        Assert.True(await PostgresAdvisoryLock.TryAcquireAsync(migration, PostgresAdvisoryLock.Schema, CancellationToken));

        await using var lease = new CatalogImportLease(db);
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.False(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        Assert.Throws<InvalidOperationException>(lease.EnsureDatabasePhase);
        Assert.False(await PostgresAdvisoryLock.TryAcquireAsync(migration, PostgresAdvisoryLock.CatalogImport, CancellationToken));

        await PostgresAdvisoryLock.ReleaseAsync(migration, PostgresAdvisoryLock.Schema);
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        lease.EnsureDatabasePhase();
    }

    [Fact]
    public async Task BriefDatabasePhasesCanReleaseTheSchemaLockWhileKeepingTheImportLockAndRecheckSchemaOnReentry()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var db = CreateContext(connectionString);
        await db.Database.MigrateAsync(CancellationToken);
        await using var lease = new CatalogImportLease(db);
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        await using (var transaction = await db.Database.BeginTransactionAsync(CancellationToken))
        {
            await Assert.ThrowsAsync<InvalidOperationException>(lease.ExitDatabasePhaseAsync);
            await transaction.CommitAsync(CancellationToken);
        }

        await lease.ExitDatabasePhaseAsync();
        Assert.Throws<InvalidOperationException>(lease.EnsureDatabasePhase);
        await using var other = new NpgsqlConnection(connectionString);
        await other.OpenAsync(CancellationToken);
        Assert.False(await PostgresAdvisoryLock.TryAcquireAsync(other, PostgresAdvisoryLock.CatalogImport, CancellationToken));
        Assert.True(await PostgresAdvisoryLock.TryAcquireAsync(other, PostgresAdvisoryLock.Schema, CancellationToken));
        Assert.False(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        await PostgresAdvisoryLock.ReleaseAsync(other, PostgresAdvisoryLock.Schema);
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        await lease.ExitDatabasePhaseAsync();

        Assert.True(await PostgresAdvisoryLock.TryAcquireAsync(other, PostgresAdvisoryLock.Schema, CancellationToken));
        await using (var schemaChange = new NpgsqlCommand("""
            INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
            VALUES ('99990101000000_FictionalFutureMigration', '10.0.16')
            """, other))
            await schemaChange.ExecuteNonQueryAsync(CancellationToken);
        await PostgresAdvisoryLock.ReleaseAsync(other, PostgresAdvisoryLock.Schema);
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => lease.TryEnterDatabasePhaseAsync(CancellationToken));
        Assert.Contains("incompatible", failure.Message);
        Assert.True(await PostgresAdvisoryLock.TryAcquireAsync(other, PostgresAdvisoryLock.CatalogImport, CancellationToken));
        await PostgresAdvisoryLock.ReleaseAsync(other, PostgresAdvisoryLock.CatalogImport);
    }

    [Fact]
    public async Task IncompatibleSchemaAfterDownloadReleasesBothLocks()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var db = CreateContext(connectionString);
        await db.Database.MigrateAsync(CancellationToken);
        await using var lease = new CatalogImportLease(db);
        Assert.True(await lease.TryAcquireAsync(CancellationToken));

        await using var schemaEditor = new NpgsqlConnection(connectionString);
        await schemaEditor.OpenAsync(CancellationToken);
        await using (var command = new NpgsqlCommand("""
            INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
            VALUES ('99990101000000_FictionalFutureMigration', '10.0.16')
            """, schemaEditor))
        {
            await command.ExecuteNonQueryAsync(CancellationToken);
        }

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => lease.TryEnterDatabasePhaseAsync(CancellationToken));
        Assert.Contains("incompatible", failure.Message);
        Assert.True(await PostgresAdvisoryLock.TryAcquireAsync(schemaEditor, PostgresAdvisoryLock.Schema, CancellationToken));
        Assert.True(await PostgresAdvisoryLock.TryAcquireAsync(schemaEditor, PostgresAdvisoryLock.CatalogImport, CancellationToken));
        await PostgresAdvisoryLock.ReleaseAsync(schemaEditor, PostgresAdvisoryLock.Schema);
        await PostgresAdvisoryLock.ReleaseAsync(schemaEditor, PostgresAdvisoryLock.CatalogImport);
    }

    [Fact]
    public async Task LostConnectionDuringDownloadCannotEnterDatabasePhaseAndAnotherImportCanStart()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var db = CreateContext(connectionString);
        await db.Database.MigrateAsync(CancellationToken);
        await using var lease = new CatalogImportLease(db);
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        var processId = ((NpgsqlConnection)db.Database.GetDbConnection()).ProcessID;

        await using var killer = new NpgsqlConnection(connectionString);
        await killer.OpenAsync(CancellationToken);
        await using var command = new NpgsqlCommand("SELECT pg_terminate_backend(@pid)", killer);
        command.Parameters.AddWithValue("pid", processId);
        Assert.Equal(true, await command.ExecuteScalarAsync(CancellationToken));

        await Assert.ThrowsAnyAsync<Exception>(() => lease.TryEnterDatabasePhaseAsync(CancellationToken));
        Assert.Throws<InvalidOperationException>(lease.EnsureDatabasePhase);
        await using var nextDb = CreateContext(connectionString);
        await using var next = new CatalogImportLease(nextDb);
        Assert.True(await next.TryAcquireAsync(CancellationToken));
        Assert.True(await next.TryEnterDatabasePhaseAsync(CancellationToken));
    }

    [Fact]
    public async Task ReopeningAPooledConnectionDoesNotRestoreThePreviousImportLease()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var db = CreateContext(connectionString);
        await db.Database.MigrateAsync(CancellationToken);
        await using var lease = new CatalogImportLease(db);
        Assert.True(await lease.TryAcquireAsync(CancellationToken));

        await db.Database.CloseConnectionAsync();
        await db.Database.OpenConnectionAsync(CancellationToken);
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => lease.TryEnterDatabasePhaseAsync(CancellationToken));
        Assert.Contains("connection was lost", failure.Message);

        await using var nextDb = CreateContext(connectionString);
        await using var next = new CatalogImportLease(nextDb);
        Assert.True(await next.TryAcquireAsync(CancellationToken));
        Assert.True(await next.TryEnterDatabasePhaseAsync(CancellationToken));
    }

    [Fact]
    public async Task CancelledDatabasePhaseReleasesImportLock()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var db = CreateContext(connectionString);
        await db.Database.MigrateAsync(CancellationToken);
        await using var lease = new CatalogImportLease(db);
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => lease.TryEnterDatabasePhaseAsync(cancelled.Token));

        await using var nextDb = CreateContext(connectionString);
        await using var next = new CatalogImportLease(nextDb);
        Assert.True(await next.TryAcquireAsync(CancellationToken));
        Assert.True(await next.TryEnterDatabasePhaseAsync(CancellationToken));
    }

    private static CarTrackDbContext CreateContext(string connectionString) => new(
        new DbContextOptionsBuilder<CarTrackDbContext>().UseNpgsql(connectionString, options =>
        {
            options.SetPostgresVersion(16, 0);
            options.MigrationsHistoryTable("__EFMigrationsHistory", "public");
        }).Options);
}
