using System.Net;
using System.Net.Sockets;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Networks;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly string appPassword = Guid.NewGuid().ToString("N");
    private readonly PostgreSqlContainer container;
    public INetwork Network { get; } = new NetworkBuilder().Build();

    public PostgresFixture() : this(null) { }

    private PostgresFixture(int? hostPort)
    {
        var builder = new PostgreSqlBuilder("postgres:16.16-trixie")
            .WithDatabase("postgres")
            .WithUsername("bootstrap")
            .WithPassword(Guid.NewGuid().ToString("N"))
            .WithNetwork(Network)
            .WithNetworkAliases("postgres");
        if (hostPort is int port)
            builder = builder.WithPortBinding(port, 5432);
        container = builder.Build();
    }

    // Docker can assign a different random host port when restarting a container.
    public static PostgresFixture CreateWithStablePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return new PostgresFixture(((IPEndPoint)listener.LocalEndpoint).Port);
    }

    public async ValueTask InitializeAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await Network.CreateAsync(cancellationToken);
        await container.StartAsync(cancellationToken);

        await using var connection = new NpgsqlConnection(container.GetConnectionString());
        await connection.OpenAsync(cancellationToken);
        // The password is generated for this disposable test container only.
        await using var command = new NpgsqlCommand(
            $"CREATE ROLE cartrack_test LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD '{appPassword}'",
            connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<string> CreateDatabaseAsync(CancellationToken cancellationToken)
    {
        var databaseName = $"cartrack_{Guid.NewGuid():N}";
        await using (var connection = new NpgsqlConnection(container.GetConnectionString()))
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand($"CREATE DATABASE {databaseName}", connection);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        // Every test owns a different database. A separate idle bootstrap pool for each one would outlive the host.
        var bootstrap = new NpgsqlConnectionStringBuilder(container.GetConnectionString()) { Database = databaseName, Pooling = false };
        await using (var connection = new NpgsqlConnection(bootstrap.ConnectionString))
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand("GRANT USAGE, CREATE ON SCHEMA public TO cartrack_test", connection);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        return new NpgsqlConnectionStringBuilder(bootstrap.ConnectionString)
        {
            Username = "cartrack_test",
            Password = appPassword,
            Pooling = true,
            MinPoolSize = 0,
            ConnectionIdleLifetime = 5,
            ConnectionPruningInterval = 2,
        }.ConnectionString;
    }

    public static string GetContainerConnectionString(string hostConnectionString) =>
        new NpgsqlConnectionStringBuilder(hostConnectionString) { Host = "postgres", Port = 5432 }.ConnectionString;

    public async Task BackupAndRestoreAsync(string sourceConnectionString, string destinationConnectionString,
        CancellationToken cancellationToken)
    {
        var source = new NpgsqlConnectionStringBuilder(sourceConnectionString).Database!;
        var destination = new NpgsqlConnectionStringBuilder(destinationConnectionString).Database!;
        if (source == destination || !source.StartsWith("cartrack_", StringComparison.Ordinal) ||
            !destination.StartsWith("cartrack_", StringComparison.Ordinal))
            throw new InvalidOperationException("Backup tests require two different isolated test databases.");

        var archive = $"/tmp/cartrack-backup-{Guid.NewGuid():N}.dump";
        try
        {
            var backup = await container.ExecAsync(["pg_dump", "--username=cartrack_test", "--dbname", source,
                "--format=custom", "--no-acl", "--file", archive], cancellationToken);
            Assert.True(backup.ExitCode == 0, "pg_dump failed in the isolated PostgreSQL test container.");

            var restore = await container.ExecAsync(["pg_restore", "--username=cartrack_test", "--dbname", destination,
                "--no-owner", "--no-acl", "--single-transaction", "--exit-on-error", archive], cancellationToken);
            Assert.True(restore.ExitCode == 0, "pg_restore failed in the isolated PostgreSQL test container.");
        }
        finally
        {
            await container.ExecAsync(["rm", "-f", "--", archive], CancellationToken.None);
        }
    }

    public Task StopDatabaseAsync(CancellationToken cancellationToken) => container.StopAsync(cancellationToken);
    public Task RestartDatabaseAsync(CancellationToken cancellationToken) => container.StartAsync(cancellationToken);

    public async ValueTask DisposeAsync()
    {
        try
        {
            await container.DisposeAsync();
        }
        finally
        {
            await Network.DisposeAsync();
        }
    }
}
