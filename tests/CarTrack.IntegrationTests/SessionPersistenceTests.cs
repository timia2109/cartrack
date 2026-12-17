using System.Collections.Concurrent;
using CarTrack.Application.Authentication;
using CarTrack.Application.Users;
using CarTrack.Infrastructure.Persistence;
using CarTrack.Infrastructure.Persistence.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class SessionPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Issuer = "https://identity.example.invalid/realms/fictional";
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EncryptedSessionsSurviveHostRestartAndLogoutAffectsOnlyOneSession()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        var renewer = new TestRenewer();
        SessionTicket first;
        SessionTicket second;

        await using (var host = CreateHost(connectionString, clock, renewer))
        {
            using var client = host.CreateClient();
            first = await CreateSessionAsync(host.Services, clock, "fictional-refresh-one", ["user", "admin"]);
            second = await CreateSessionAsync(host.Services, clock, "fictional-refresh-two", ["user"]);
            Assert.NotEqual(first.Id, second.Id);

            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(CancellationToken);
            await using var command = new NpgsqlCommand(
                "SELECT \"EncryptedRefreshToken\" FROM public.\"UserSessions\" WHERE \"Id\" = @id", connection);
            command.Parameters.AddWithValue("id", first.Id);
            var stored = Assert.IsType<string>(await command.ExecuteScalarAsync(CancellationToken));
            Assert.DoesNotContain("fictional-refresh-one", stored);
        }

        clock.Advance(TimeSpan.FromMinutes(15));
        await using var restarted = CreateHost(connectionString, clock, renewer);
        using var restartedClient = restarted.CreateClient();
        Assert.Equal(SessionAccessStatus.Authenticated, (await ValidateAsync(restarted.Services, first.Id)).Status);
        Assert.Contains("fictional-refresh-one", renewer.Tokens);

        await EndAsync(restarted.Services, first.Id);
        Assert.Equal(SessionAccessStatus.Unauthenticated, (await ValidateAsync(restarted.Services, first.Id)).Status);
        Assert.Equal(SessionAccessStatus.Authenticated, (await ValidateAsync(restarted.Services, second.Id)).Status);
    }

    [Fact]
    public async Task IdleAndAbsoluteLimitsAndCleanupAreEnforced()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        var renewer = new TestRenewer();
        await using var host = CreateHost(connectionString, clock, renewer);
        using var client = host.CreateClient();
        var active = await CreateSessionAsync(host.Services, clock, "fictional-active", ["user"]);
        var idle = await CreateSessionAsync(host.Services, clock, "fictional-idle", ["user"]);

        clock.Advance(TimeSpan.FromDays(6));
        Assert.Equal(SessionAccessStatus.Authenticated, (await ValidateAsync(host.Services, active.Id)).Status);
        clock.Advance(TimeSpan.FromDays(1));
        await using (var scope = host.Services.CreateAsyncScope())
        {
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<UserSessionService>()
                .RemoveExpiredAsync(CancellationToken));
        }
        Assert.Equal(SessionAccessStatus.Unauthenticated, (await ValidateAsync(host.Services, idle.Id)).Status);
        Assert.Equal(SessionAccessStatus.Authenticated, (await ValidateAsync(host.Services, active.Id)).Status);

        for (var day = 13; day <= 25; day += 6)
        {
            clock.Advance(TimeSpan.FromDays(6));
            Assert.Equal(SessionAccessStatus.Authenticated, (await ValidateAsync(host.Services, active.Id)).Status);
        }
        clock.Advance(TimeSpan.FromDays(4));
        Assert.Equal(SessionAccessStatus.Authenticated, (await ValidateAsync(host.Services, active.Id)).Status);
        clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(SessionAccessStatus.Unauthenticated, (await ValidateAsync(host.Services, active.Id)).Status);
    }

    [Fact]
    public async Task ParallelRefreshAcrossHostsRotatesOnceAndReplacesRoles()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        var renewer = new TestRenewer
        {
            Respond = async cancellationToken =>
            {
                await Task.Delay(150, cancellationToken);
                return Successful("fictional-rotated-token", ["user"]);
            },
        };
        await using var first = CreateHost(connectionString, clock, renewer);
        await using var second = CreateHost(connectionString, clock, renewer);
        using var firstClient = first.CreateClient();
        using var secondClient = second.CreateClient();
        var ticket = await CreateSessionAsync(first.Services, clock, "fictional-original-token", ["user", "admin"]);

        clock.Advance(TimeSpan.FromMinutes(15));
        var accesses = await Task.WhenAll(Enumerable.Range(0, 8).Select(index =>
            ValidateAsync(index % 2 == 0 ? first.Services : second.Services, ticket.Id)));

        Assert.Single(renewer.Tokens);
        Assert.All(accesses, access =>
        {
            Assert.Equal(SessionAccessStatus.Authenticated, access.Status);
            Assert.Equal(["user"], access.ClientRoles);
        });

        clock.Advance(TimeSpan.FromMinutes(15));
        Assert.Equal(SessionAccessStatus.Authenticated, (await ValidateAsync(second.Services, ticket.Id)).Status);
        Assert.Equal(["fictional-original-token", "fictional-rotated-token"], renewer.Tokens.ToArray());
    }

    [Fact]
    public async Task TemporaryProviderFailureBlocksAccessUntilSuccessfulRetry()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        var renewer = new TestRenewer
        {
            Respond = _ => Task.FromResult(new SessionRenewalResult { Outcome = SessionRenewalOutcome.TemporarilyUnavailable }),
        };
        await using var host = CreateHost(connectionString, clock, renewer);
        using var client = host.CreateClient();
        var ticket = await CreateSessionAsync(host.Services, clock, "fictional-temporary", ["user"]);

        clock.Advance(TimeSpan.FromMinutes(15));
        Assert.Equal(SessionAccessStatus.ProviderUnavailable, (await ValidateAsync(host.Services, ticket.Id)).Status);
        Assert.Equal(SessionAccessStatus.ProviderUnavailable, (await ValidateAsync(host.Services, ticket.Id)).Status);
        renewer.Respond = _ => Task.FromResult(Successful(null, ["user"]));
        Assert.Equal(SessionAccessStatus.Authenticated, (await ValidateAsync(host.Services, ticket.Id)).Status);
        Assert.Equal(3, renewer.Tokens.Count);
        Assert.All(renewer.Tokens, value => Assert.Equal("fictional-temporary", value));
    }

    [Theory]
    [InlineData(SessionRenewalOutcome.Succeeded)]
    [InlineData(SessionRenewalOutcome.Rejected)]
    [InlineData(SessionRenewalOutcome.Uncertain)]
    public async Task RevokedOrUncertainSessionEndsWithoutDeletingUser(SessionRenewalOutcome outcome)
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        var renewer = new TestRenewer
        {
            Respond = _ => Task.FromResult(new SessionRenewalResult { Outcome = outcome, ClientRoles = ["admin"] }),
        };
        await using var host = CreateHost(connectionString, clock, renewer);
        using var client = host.CreateClient();
        var ticket = await CreateSessionAsync(host.Services, clock, "fictional-revoked", ["user", "admin"]);

        clock.Advance(TimeSpan.FromMinutes(15));
        Assert.Equal(SessionAccessStatus.Unauthenticated, (await ValidateAsync(host.Services, ticket.Id)).Status);
        Assert.Equal(SessionAccessStatus.Unauthenticated, (await ValidateAsync(host.Services, ticket.Id)).Status);
        Assert.Single(renewer.Tokens);
        await using var scope = host.Services.CreateAsyncScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<CarTrackDbContext>().Users.CountAsync(CancellationToken));
    }

    [Fact]
    public async Task LogoutDuringRenewalCannotReactivateDeletedSession()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var renewer = new TestRenewer
        {
            Respond = async cancellationToken =>
            {
                started.SetResult();
                await resume.Task.WaitAsync(cancellationToken);
                return Successful("fictional-late-token", ["user"]);
            },
        };
        await using var host = CreateHost(connectionString, clock, renewer);
        using var client = host.CreateClient();
        var ticket = await CreateSessionAsync(host.Services, clock, "fictional-logout-race", ["user"]);
        clock.Advance(TimeSpan.FromMinutes(15));

        var validation = ValidateAsync(host.Services, ticket.Id);
        await started.Task.WaitAsync(CancellationToken);
        try
        {
            await EndAsync(host.Services, ticket.Id);
        }
        finally
        {
            resume.SetResult();
        }

        Assert.Equal(SessionAccessStatus.Unauthenticated, (await validation).Status);
        Assert.Equal(SessionAccessStatus.Unauthenticated, (await ValidateAsync(host.Services, ticket.Id)).Status);
        Assert.Single(renewer.Tokens);
    }

    [Fact]
    public async Task InterruptedRefreshIsNotReplayed()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        var renewer = new TestRenewer();
        await using var host = CreateHost(connectionString, clock, renewer);
        using var client = host.CreateClient();
        var ticket = await CreateSessionAsync(host.Services, clock, "fictional-interrupted", ["user"]);

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE public."UserSessions" SET "RefreshAttemptStartedAt" = {clock.GetUtcNow()} WHERE "Id" = {ticket.Id}
                """, CancellationToken);
        }

        Assert.Equal(SessionAccessStatus.Unauthenticated, (await ValidateAsync(host.Services, ticket.Id)).Status);
        Assert.Empty(renewer.Tokens);
    }

    private static WebApplicationFactory<Program> CreateHost(string connectionString, TestClock clock, TestRenewer renewer) =>
        CarTrackTestHost.Create(connectionString).WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.AddSingleton<TimeProvider>(clock);
            services.AddSingleton<IIdentityProviderSessionClient>(renewer);
            services.AddScoped<UserSessionService>();
        }));

    private static async Task<SessionTicket> CreateSessionAsync(IServiceProvider services, TestClock clock,
        string token, string[] roles)
    {
        await using var scope = services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<IUserProvisioner>()
            .ProvisionAsync(Issuer, "fictional-subject", null, clock.GetUtcNow(), CancellationToken);
        return await scope.ServiceProvider.GetRequiredService<UserSessionService>()
            .CreateAsync(user.Id, token, roles, CancellationToken);
    }

    private static async Task<SessionAccess> ValidateAsync(IServiceProvider services, Guid sessionId)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<UserSessionService>().ValidateAsync(sessionId, CancellationToken);
    }

    private static async Task EndAsync(IServiceProvider services, Guid sessionId)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<UserSessionService>().EndAsync(sessionId, CancellationToken);
    }

    private static SessionRenewalResult Successful(string? refreshToken, string[] roles) => new()
    {
        Outcome = SessionRenewalOutcome.Succeeded,
        RefreshToken = refreshToken,
        ClientRoles = roles,
    };

    private sealed class TestClock : TimeProvider
    {
        private long ticks = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).UtcTicks;
        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref ticks), TimeSpan.Zero);
        public void Advance(TimeSpan time) => Interlocked.Add(ref ticks, time.Ticks);
    }

    private sealed class TestRenewer : IIdentityProviderSessionClient
    {
        public ConcurrentQueue<string> Tokens { get; } = new();
        public Func<CancellationToken, Task<SessionRenewalResult>> Respond { get; set; } =
            _ => Task.FromResult(Successful(null, ["user"]));

        public Task<SessionRenewalResult> RenewAsync(string issuer, string subject, string refreshToken,
            CancellationToken cancellationToken)
        {
            Tokens.Enqueue(refreshToken);
            return Respond(cancellationToken);
        }
    }
}
