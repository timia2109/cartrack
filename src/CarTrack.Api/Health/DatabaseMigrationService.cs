using CarTrack.Infrastructure.Persistence;
using Npgsql;

namespace CarTrack.Api.Health;

internal sealed class DatabaseMigrationService(IServiceScopeFactory scopeFactory) : IHostedLifecycleService
{
    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var migrator = scope.ServiceProvider.GetRequiredService<DatabaseMigrator>();
        try
        {
            await migrator.MigrateAsync(cancellationToken);
        }
        catch (PostgresException exception)
        {
            throw new InvalidOperationException($"CarTrack database migration failed (PostgreSQL SQLSTATE {exception.SqlState}).");
        }
        catch (NpgsqlException)
        {
            throw new InvalidOperationException("CarTrack could not communicate with PostgreSQL during startup migrations.");
        }
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
