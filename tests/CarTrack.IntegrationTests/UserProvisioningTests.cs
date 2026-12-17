using CarTrack.Application.Users;
using CarTrack.Domain.Users;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class UserProvisioningTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Issuer = "https://identity.example.invalid/realms/fictional";
    private static readonly DateTimeOffset FirstLogin = new(2026, 1, 5, 12, 0, 0, TimeSpan.Zero);
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ParallelFirstLoginsCreateExactlyOneUuidV7User()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();

        var users = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ProvisionAsync(
            host.Services, Issuer, "fictional-subject", "Fictional Driver", FirstLogin)));

        Assert.Single(users.Select(user => user.Id).Distinct());
        Assert.Equal(7, users[0].Id.Version);
        Assert.All(users, user =>
        {
            Assert.Equal(FirstLogin, user.CreatedAt);
            Assert.Equal(FirstLogin, user.LastLoginAt);
            Assert.Null(user.Language);
            Assert.Equal(UserTheme.System, user.Theme);
        });

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        Assert.Equal(1, await db.Users.CountAsync(CancellationToken));
    }

    [Fact]
    public async Task SubsequentLoginsPreservePreferencesAndCreatedAt()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        var first = await ProvisionAsync(host.Services, Issuer, "fictional-subject", "Original Name", FirstLogin);

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE public."Users" SET "Language" = 'de', "Theme" = 'Dark', "DefaultPlateCountryCode" = 'DE'
                WHERE "Id" = {first.Id}
                """, CancellationToken);
        }

        var latestLogin = FirstLogin.AddHours(1);
        var second = await ProvisionAsync(host.Services, Issuer, "fictional-subject", "Updated Name", latestLogin);
        var outOfOrder = await ProvisionAsync(host.Services, Issuer, "fictional-subject", "Old Name", FirstLogin.AddMinutes(1));

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(first.Id, outOfOrder.Id);
        Assert.Equal(FirstLogin, outOfOrder.CreatedAt);
        Assert.Equal(latestLogin, outOfOrder.LastLoginAt);
        Assert.Equal("Updated Name", outOfOrder.DisplayName);
        Assert.Equal("de", outOfOrder.Language);
        Assert.Equal(UserTheme.Dark, outOfOrder.Theme);
        Assert.Equal("DE", outOfOrder.DefaultPlateCountryCode);
    }

    [Fact]
    public async Task IssuerAndSubjectTogetherIdentifyTheUser()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();

        var first = await ProvisionAsync(host.Services, Issuer, "fictional-subject", "Same Name", FirstLogin);
        var otherIssuer = await ProvisionAsync(host.Services, "https://other.example.invalid/realms/fictional",
            "fictional-subject", "Same Name", FirstLogin);
        var otherSubject = await ProvisionAsync(host.Services, Issuer, "other-fictional-subject", "Same Name", FirstLogin);

        Assert.Equal(3, new[] { first.Id, otherIssuer.Id, otherSubject.Id }.Distinct().Count());
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        Assert.Equal(3, await db.Users.CountAsync(CancellationToken));
    }

    private static async Task<CarTrackUser> ProvisionAsync(
        IServiceProvider services, string issuer, string subject, string? displayName, DateTimeOffset loginTime)
    {
        await using var scope = services.CreateAsyncScope();
        var provisioner = scope.ServiceProvider.GetRequiredService<IUserProvisioner>();
        return await provisioner.ProvisionAsync(issuer, subject, displayName, loginTime, CancellationToken);
    }
}
