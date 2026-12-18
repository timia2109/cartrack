using CarTrack.Application.Users;
using CarTrack.Domain.Catalog;
using CarTrack.Domain.Users;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class CatalogTypePreferenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private const string Provider = "fictional-provider";

    [Fact]
    public async Task DefaultsAndExplicitOverridesRemainPersonalAcrossCatalogRetirementAndReactivation()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var first = CarTrackUser.Create("https://example.invalid/issuer", "fixture-a", null, DateTimeOffset.UtcNow);
        var second = CarTrackUser.Create("https://example.invalid/issuer", "fixture-b", null, DateTimeOffset.UtcNow);
        var types = new long[] { 1, 2, 3, 5, 7, 10001, 10002, 10003 }.Select(id => new CatalogVehicleType
        {
            Provider = Provider, ExternalId = id, Name = $"Fiktiver Typ {id}", ContentHash = new string('0', 64),
        }).ToArray();
        var foreignType = new CatalogVehicleType
        {
            Provider = "other-provider", ExternalId = 1, Name = "Fiktiver anderer Provider", ContentHash = new string('0', 64),
        };
        db.AddRange(first, second, foreignType);
        db.AddRange(types);
        await db.SaveChangesAsync(CancellationToken);
        var preferences = scope.ServiceProvider.GetRequiredService<IUserCatalogTypePreferences>();
        async Task<long[]> EnabledAsync(Guid userId) => (await preferences.ReadAsync(userId, Provider, CancellationToken))
            .Where(type => type.Enabled).Select(type => type.ExternalId).Order().ToArray();
        Assert.Equal(new long[] { 1, 2, 3, 7 }, await EnabledAsync(first.Id));
        Assert.Equal(8, (await preferences.ReadAsync(first.Id, Provider, CancellationToken)).Count);
        var motorcycle = types.Single(type => type.ExternalId == 1);
        var bus = types.Single(type => type.ExternalId == 5);
        Assert.True(await preferences.SetAsync(first.Id, Provider, motorcycle.Id, false, CancellationToken));
        Assert.True(await preferences.SetAsync(first.Id, Provider, bus.Id, true, CancellationToken));
        Assert.False(await preferences.SetAsync(first.Id, Provider, foreignType.Id, true, CancellationToken));
        Assert.False(await preferences.SetAsync(Guid.CreateVersion7(), Provider, bus.Id, true, CancellationToken));
        Assert.Equal(new long[] { 2, 3, 5, 7 }, await EnabledAsync(first.Id));
        Assert.Equal(new long[] { 1, 2, 3, 7 }, await EnabledAsync(second.Id));

        motorcycle.IsActive = false;
        await db.SaveChangesAsync(CancellationToken);
        Assert.DoesNotContain(await preferences.ReadAsync(first.Id, Provider, CancellationToken), type => type.Id == motorcycle.Id);
        Assert.False(await preferences.SetAsync(first.Id, Provider, motorcycle.Id, true, CancellationToken));
        motorcycle.IsActive = true;
        await db.SaveChangesAsync(CancellationToken);
        Assert.Equal(new long[] { 2, 3, 5, 7 }, await EnabledAsync(first.Id));
        Assert.Equal(2, await db.UserCatalogVehicleTypePreferences.CountAsync(CancellationToken));
        foreach (var type in types)
            Assert.True(await preferences.SetAsync(first.Id, Provider, type.Id, false, CancellationToken));
        Assert.Empty(await EnabledAsync(first.Id));
        Assert.Equal(new long[] { 1, 2, 3, 7 }, await EnabledAsync(second.Id));
    }

    [Fact]
    public async Task ConcurrentFirstUpdatesUseOnePreferenceRow()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var user = CarTrackUser.Create("https://example.invalid/issuer", "fixture", null, DateTimeOffset.UtcNow);
        var type = new CatalogVehicleType { Provider = Provider, ExternalId = 5, Name = "Fiktiver Typ", ContentHash = new string('0', 64) };
        db.AddRange(user, type);
        await db.SaveChangesAsync(CancellationToken);

        async Task<bool> ChangeAsync(bool enabled)
        {
            await using var concurrentScope = host.Services.CreateAsyncScope();
            return await concurrentScope.ServiceProvider.GetRequiredService<IUserCatalogTypePreferences>()
                .SetAsync(user.Id, Provider, type.Id, enabled, CancellationToken);
        }
        var changed = await Task.WhenAll(ChangeAsync(true), ChangeAsync(false));
        Assert.All(changed, value => Assert.True(value));
        Assert.Single(await db.UserCatalogVehicleTypePreferences.AsNoTracking().ToArrayAsync(CancellationToken));
    }
}
