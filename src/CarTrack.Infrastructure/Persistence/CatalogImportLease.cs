using System.Data;
using CarTrack.Application.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace CarTrack.Infrastructure.Persistence;

public sealed class CatalogImportLease(CarTrackDbContext db) : ICatalogImportSession
{
    private NpgsqlConnection? connection;
    private int backendProcessId;
    private bool connectionLost;
    private bool importLockAttempted;
    private bool schemaLockAttempted;
    private bool schemaLockHeld;

    public async Task<bool> TryAcquireAsync(CancellationToken cancellationToken)
    {
        if (connection is not null)
            throw new InvalidOperationException("The catalog import lease is already active.");

        await db.Database.OpenConnectionAsync(cancellationToken);
        connection = (NpgsqlConnection)db.Database.GetDbConnection();
        connectionLost = false;
        connection.StateChange += OnConnectionStateChanged;

        try
        {
            backendProcessId = connection.ProcessID;
            importLockAttempted = true;
            if (await PostgresAdvisoryLock.TryAcquireAsync(connection, PostgresAdvisoryLock.CatalogImport, cancellationToken))
                return true;

            importLockAttempted = false;
            await DisposeAsync();
            return false;
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async Task<bool> TryEnterDatabasePhaseAsync(CancellationToken cancellationToken)
    {
        if (schemaLockAttempted)
            throw new InvalidOperationException("The catalog database phase is already active.");

        try
        {
            EnsureConnection();
            schemaLockAttempted = true;
            if (!await PostgresAdvisoryLock.TryAcquireAsync(connection!, PostgresAdvisoryLock.Schema, cancellationToken))
            {
                schemaLockAttempted = false;
                return false;
            }

            var appliedMigrations = await db.Database.GetAppliedMigrationsAsync(cancellationToken);
            if (!appliedMigrations.SequenceEqual(db.Database.GetMigrations()))
                throw new InvalidOperationException("The database schema is incompatible with this version of CarTrack.");

            EnsureConnection();
            schemaLockHeld = true;
            return true;
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public void EnsureDatabasePhase()
    {
        if (!schemaLockHeld)
            throw new InvalidOperationException("The catalog database phase is not active.");
        EnsureConnection();
    }

    public async Task ExitDatabasePhaseAsync()
    {
        EnsureDatabasePhase();
        if (db.Database.CurrentTransaction is not null)
            throw new InvalidOperationException("Finish the catalog database transaction before releasing the schema lock.");

        try
        {
            await PostgresAdvisoryLock.ReleaseAsync(connection!, PostgresAdvisoryLock.Schema);
            schemaLockHeld = false;
            schemaLockAttempted = false;
            EnsureConnection();
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async Task<ICatalogImportTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
    {
        EnsureDatabasePhase();
        return new ImportTransaction(await db.Database.BeginTransactionAsync(cancellationToken));
    }

    public void ClearTrackedState() => db.ChangeTracker.Clear();

    private sealed class ImportTransaction(IDbContextTransaction transaction) : ICatalogImportTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }

    private void EnsureConnection()
    {
        if (connection is null || !importLockAttempted || connectionLost || connection.State != ConnectionState.Open ||
            connection.ProcessID != backendProcessId)
            throw new InvalidOperationException("The catalog import database connection was lost.");
    }

    private void OnConnectionStateChanged(object? sender, StateChangeEventArgs change)
    {
        if (change.CurrentState is ConnectionState.Closed or ConnectionState.Broken)
            connectionLost = true;
    }

    public async ValueTask DisposeAsync()
    {
        if (connection is null)
            return;

        var current = connection;
        current.StateChange -= OnConnectionStateChanged;
        connection = null;
        try
        {
            if (schemaLockAttempted)
                await PostgresAdvisoryLock.ReleaseAsync(current, PostgresAdvisoryLock.Schema);
        }
        finally
        {
            try
            {
                if (importLockAttempted)
                    await PostgresAdvisoryLock.ReleaseAsync(current, PostgresAdvisoryLock.CatalogImport);
            }
            finally
            {
                schemaLockHeld = false;
                schemaLockAttempted = false;
                importLockAttempted = false;
                await db.Database.CloseConnectionAsync();
            }
        }
    }
}
