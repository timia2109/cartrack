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

    public PostgresFixture()
    {
        container = new PostgreSqlBuilder("postgres:16.16-trixie")
            .WithDatabase("postgres")
            .WithUsername("bootstrap")
            .WithPassword(Guid.NewGuid().ToString("N"))
            .WithNetwork(Network)
            .WithNetworkAliases("postgres")
            .Build();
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

        var bootstrap = new NpgsqlConnectionStringBuilder(container.GetConnectionString()) { Database = databaseName };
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
        }.ConnectionString;
    }

    public static string GetContainerConnectionString(string hostConnectionString) =>
        new NpgsqlConnectionStringBuilder(hostConnectionString) { Host = "postgres", Port = 5432 }.ConnectionString;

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
