using System.Net;
using System.Text;
using CarTrack.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class StartupMigrationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("Production", "http://127.0.0.1:8080")]
    [InlineData("Development", "http://cartrack.example.invalid")]
    [InlineData("Development", "http://localhost:3000/path")]
    public async Task HttpOriginIsRejectedOutsideLoopbackDevelopment(string environment, string origin)
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString).WithWebHostBuilder(builder => builder
            .UseEnvironment(environment)
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["App:PublicUrl"] = origin })));
        var failure = Assert.ThrowsAny<Exception>(() => host.CreateClient());
        Assert.Contains("App__PublicUrl", failure.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task InvalidHistoryTimeZonePreventsStartup()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString).WithWebHostBuilder(builder => builder
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["App:TimeZone"] = "Invalid/Fixture" })));
        var failure = Assert.ThrowsAny<Exception>(() => host.CreateClient());
        Assert.Contains("App__TimeZone", failure.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProductionRecognizesHttpsOnlyFromAnExplicitlyTrustedProxy()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString).WithWebHostBuilder(builder => builder
            .UseEnvironment("Production")
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["App:TrustedProxies:0"] = "192.0.2.1" })));
        using var client = host.CreateClient();

        async Task<HttpContext> ForwardedRequestAsync(string address) => await host.Server.SendAsync(context =>
        {
            context.Request.Method = HttpMethods.Get;
            context.Request.Scheme = "http";
            context.Request.Host = new HostString("cartrack.example.invalid");
            context.Request.Path = "/health/live";
            context.Request.Headers["X-Forwarded-Proto"] = "https";
            context.Connection.RemoteIpAddress = IPAddress.Parse(address);
        }, CancellationToken);

        var trusted = await ForwardedRequestAsync("192.0.2.1");
        Assert.Equal(StatusCodes.Status200OK, trusted.Response.StatusCode);
        Assert.Equal("https", trusted.Request.Scheme);
        var untrusted = await ForwardedRequestAsync("192.0.2.2");
        Assert.Equal(StatusCodes.Status200OK, untrusted.Response.StatusCode);
        Assert.Equal("http", untrusted.Request.Scheme);
    }

    [Fact]
    public async Task ConcurrentFirstStartsAndRestartApplyEachMigrationOnce()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var first = CarTrackTestHost.Create(connectionString);
        await using var second = CarTrackTestHost.Create(connectionString);

        var clients = await Task.WhenAll(
            Task.Run(first.CreateClient, CancellationToken),
            Task.Run(second.CreateClient, CancellationToken));

        foreach (var client in clients)
        {
            using (client)
            {
                Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready", CancellationToken)).StatusCode);
            }
        }

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(CancellationToken);
        long expectedMigrationCount;
        await using (var scope = first.Services.CreateAsyncScope())
        {
            expectedMigrationCount = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>()
                .Database.GetMigrations().LongCount();
        }
        Assert.Equal(expectedMigrationCount, await ScalarAsync(connection, "SELECT count(*) FROM public.\"__EFMigrationsHistory\""));
        Assert.Equal(3L, await ScalarAsync(connection, """
            SELECT count(*) FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name IN ('DataProtectionKeys', '__EFMigrationsHistory', 'Users')
            """));
        Assert.Equal(true, await ScalarAsync(connection, """
            SELECT NOT (rolsuper OR rolcreatedb OR rolcreaterole)
            FROM pg_roles WHERE rolname = current_user
            """));
        Assert.Equal(false, await ScalarAsync(connection, "SELECT has_database_privilege(current_database(), 'CREATE')"));
        Assert.Equal(16, await ScalarAsync(connection, "SELECT current_setting('server_version_num')::integer / 10000"));

        var protector = first.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("restart-test");
        var protectedFixture = protector.Protect("fictional keyring persistence check");
        Assert.True(Assert.IsType<long>(await ScalarAsync(connection, "SELECT count(*) FROM public.\"DataProtectionKeys\"")) > 0);
        await first.DisposeAsync();
        await second.DisposeAsync();

        await using var restart = CarTrackTestHost.Create(connectionString);
        using var restartedClient = restart.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await restartedClient.GetAsync("/health/ready", CancellationToken)).StatusCode);
        var restartedProtector = restart.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("restart-test");
        Assert.Equal("fictional keyring persistence check", restartedProtector.Unprotect(protectedFixture));
        Assert.True(Assert.IsType<long>(await ScalarAsync(connection, "SELECT count(*) FROM public.\"DataProtectionKeys\"")) > 0);
        Assert.Equal(expectedMigrationCount, await ScalarAsync(connection, "SELECT count(*) FROM public.\"__EFMigrationsHistory\""));
    }

    [Fact]
    public async Task StartUpgradesInitialSchemaAndPreservesExistingData()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var options = new DbContextOptionsBuilder<CarTrackDbContext>()
            .UseNpgsql(connectionString, postgresOptions => postgresOptions.SetPostgresVersion(16, 0)
                .MigrationsHistoryTable("__EFMigrationsHistory", "public"))
            .Options;

        await using (var original = new CarTrackDbContext(options))
        {
            await original.GetService<IMigrator>().MigrateAsync("20261217111422_InitialCreate", CancellationToken);
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<CarTrackDbContext>(builder => builder.UseNpgsql(connectionString));
        services.AddDataProtection().SetApplicationName("CarTrack").PersistKeysToDbContext<CarTrackDbContext>();
        string protectedFixture;
        await using (var originalServices = services.BuildServiceProvider())
        {
            protectedFixture = originalServices.GetRequiredService<IDataProtectionProvider>()
                .CreateProtector("upgrade-test").Protect("fictional upgrade check");
        }

        await using var upgraded = CarTrackTestHost.Create(connectionString);
        using var client = upgraded.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready", CancellationToken)).StatusCode);
        await using var scope = upgraded.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        Assert.Equal("fictional upgrade check", scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("upgrade-test").Unprotect(protectedFixture));
        Assert.Equal(0, await db.Users.CountAsync(CancellationToken));
        Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync(CancellationToken));
    }

    [Fact]
    public async Task OccupiedSchemaLockAbortsStartupAndReleaseAllowsASecondStart()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var holder = new NpgsqlConnection(connectionString);
        await holder.OpenAsync(CancellationToken);
        await ExecuteAsync(holder, $"SELECT pg_advisory_lock({PostgresAdvisoryLock.Schema})");

        await using var blocked = CarTrackTestHost.Create(connectionString, "00:00:00.500");
        var error = Assert.ThrowsAny<Exception>(() => blocked.CreateClient());
        Assert.Contains("Timed out waiting for the CarTrack database schema lock", error.ToString());

        await ExecuteAsync(holder, $"SELECT pg_advisory_unlock({PostgresAdvisoryLock.Schema})");
        await using var retry = CarTrackTestHost.Create(connectionString);
        using var client = retry.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready", CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task FailedMigrationAbortsStartupAndReleasesSchemaLock()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(CancellationToken);
        await ExecuteAsync(connection, "CREATE TABLE public.\"DataProtectionKeys\" (unexpected integer)");

        await using var broken = CarTrackTestHost.Create(connectionString);
        var error = Assert.ThrowsAny<Exception>(() => broken.CreateClient());
        Assert.Contains("PostgreSQL SQLSTATE 42P07", error.ToString());
        Assert.Equal(true, await ScalarAsync(connection, $"SELECT pg_try_advisory_lock({PostgresAdvisoryLock.Schema})"));
        await ExecuteAsync(connection, $"SELECT pg_advisory_unlock({PostgresAdvisoryLock.Schema})");
        await ExecuteAsync(connection, "DROP TABLE public.\"DataProtectionKeys\"");

        await using var retry = CarTrackTestHost.Create(connectionString);
        using var client = retry.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready", CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task CancelledMigrationWaitAllowsRetry()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var holder = new NpgsqlConnection(connectionString);
        await holder.OpenAsync(CancellationToken);
        await ExecuteAsync(holder, $"SELECT pg_advisory_lock({PostgresAdvisoryLock.Schema})");

        await using var scope = host.Services.CreateAsyncScope();
        var migrator = scope.ServiceProvider.GetRequiredService<DatabaseMigrator>();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMilliseconds(250));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => migrator.MigrateAsync(cancellation.Token));

        await ExecuteAsync(holder, $"SELECT pg_advisory_unlock({PostgresAdvisoryLock.Schema})");
        await migrator.MigrateAsync(CancellationToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready", CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task UnknownAppliedMigrationRejectsOlderHost()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using (var first = CarTrackTestHost.Create(connectionString))
        {
            using var client = first.CreateClient();
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready", CancellationToken)).StatusCode);
        }

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(CancellationToken);
        await ExecuteAsync(connection, """
            INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
            VALUES ('99990101000000_FutureMigration', '99.0.0')
            """);

        await using var incompatible = CarTrackTestHost.Create(connectionString);
        var error = Assert.ThrowsAny<Exception>(() => incompatible.CreateClient());
        Assert.Contains("database schema is incompatible", error.ToString());
    }

    [Fact]
    public async Task UnavailableSchemaDegradesReadinessButNotLiveness()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready", CancellationToken)).StatusCode);

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(CancellationToken);
        await ExecuteAsync(connection, "DROP TABLE public.\"DataProtectionKeys\"");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live", CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task DatabaseOutageAfterStartupDegradesReadinessAndRecoversWithoutHostRestart()
    {
        await using var isolated = PostgresFixture.CreateWithStablePort();
        await isolated.InitializeAsync();
        var connectionString = await isolated.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready", CancellationToken)).StatusCode);

        await isolated.StopDatabaseAsync(CancellationToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready", CancellationToken)).StatusCode);
        await isolated.RestartDatabaseAsync(CancellationToken);
        // A request can still encounter a stale pooled connection while PostgreSQL is recovering.
        using var recovery = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        recovery.CancelAfter(TimeSpan.FromSeconds(30));
        while (true)
        {
            using var response = await client.GetAsync("/health/ready", recovery.Token);
            if (response.StatusCode == HttpStatusCode.OK) break;
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            await Task.Delay(TimeSpan.FromMilliseconds(250), recovery.Token);
        }
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/v1/nonexistent")]
    [InlineData("/auth/nonexistent")]
    [InlineData("/health/nonexistent")]
    public async Task UnknownBackendRouteDoesNotFallBackToSpa(string path)
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        using var response = await client.GetAsync(path, CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OidcCallbackWithoutStateIsRejected()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        using var response = await client.GetAsync("/signin-oidc", CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task StaticSpaUsesRootFallbackButMissingAssetsReturnNotFound()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var webRoot = Directory.CreateTempSubdirectory("cartrack-spa-");
        const string index = "<!doctype html><title>CarTrack test fixture</title>";
        try
        {
            await File.WriteAllTextAsync(Path.Combine(webRoot.FullName, "index.html"), index, CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(webRoot.FullName, "app.js"), "export {};", CancellationToken);
            await using var host = CarTrackTestHost.Create(connectionString)
                .WithWebHostBuilder(builder => builder.UseEnvironment("Production").UseWebRoot(webRoot.FullName));
            using var client = host.CreateClient();

            Assert.Equal(index, await client.GetStringAsync("/", CancellationToken));
            Assert.Equal(index, await client.GetStringAsync("/garage/history", CancellationToken));
            Assert.Equal("export {};", await client.GetStringAsync("/app.js", CancellationToken));
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/missing.js", CancellationToken)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/nonexistent", CancellationToken)).StatusCode);
        }
        finally
        {
            webRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task PrivateQueryAndExceptionDetailsStayOutOfLogsAndProblemResponse()
    {
        const string privateMarker = "fictional-private-vehicle-detail";
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        using var logs = new CapturedLogs();
        await using var host = CarTrackTestHost.Create(connectionString)
            .WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        using var client = host.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/v1/nonexistent?q={privateMarker}", CancellationToken)).StatusCode);

        await using var scope = host.Services.CreateAsyncScope();
        await using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Response.Body = body;
        var handler = scope.ServiceProvider.GetServices<IExceptionHandler>().Single();

        Assert.True(await handler.TryHandleAsync(context,
            new InvalidOperationException(privateMarker), CancellationToken));
        Assert.Equal(500, context.Response.StatusCode);
        var problem = Encoding.UTF8.GetString(body.ToArray());
        Assert.Contains("unexpected_error", problem);
        Assert.DoesNotContain(privateMarker, problem);
        Assert.Contains(logs.Messages, message => message.Contains("Unhandled request failure"));
        Assert.DoesNotContain(logs.Messages, message => message.Contains(privateMarker));
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync(CancellationToken);
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(CancellationToken);
    }
}
