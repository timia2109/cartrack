using CarTrack.Application.RecycleBin;
using CarTrack.Domain.Images;
using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class VehicleImagePersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly WikimediaAttribution Attribution = new("Fixture", "https://commons.wikimedia.org/wiki/File:CarTrack-fixture.webp", "Fictional artist", "CC BY 4.0", "https://creativecommons.org/licenses/by/4.0/", null, "Converted to WebP.");

    [Fact]
    public async Task PrivateImagesAreOwnerScopedAndPublicContentSurvivesOnlyWhileReferenced()
    {
        var connectionString = await postgres.CreateDatabaseAsync(Token);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        var now = DateTimeOffset.UtcNow;
        var owner = CarTrackUser.Create("https://example.invalid/fixture", "images-owner", null, now);
        var other = CarTrackUser.Create("https://example.invalid/fixture", "images-other", null, now);
        var profile = new VehicleProfile { ManufacturerName = "Example", ModelName = "Fixture" };
        var first = Vehicle.Create(owner.Id, profile, now);
        var second = Vehicle.Create(other.Id, profile, now);
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory,"Fixtures","VehicleImages","fixture.webp"), Token);
        var publicContent = PublicVehicleImageContent.Create(bytes, bytes, 1200, 600);
        var firstPublic = VehicleImage.CreateWikimedia(owner.Id, first.Id, publicContent, Attribution, now);
        var secondPublic = VehicleImage.CreateWikimedia(other.Id, second.Id, publicContent, Attribution, now);
        var privateFirst = VehicleImage.CreateUpload(owner.Id, first.Id, bytes, bytes, 1200, 600, now);
        privateFirst.SetPrimary(true);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            db.AddRange(owner, other, first, second, publicContent, firstPublic, secondPublic, privateFirst);
            await db.SaveChangesAsync(Token);
            var privateOther = VehicleImage.CreateUpload(other.Id, first.Id, bytes, bytes, 1200, 600, now);
            db.Add(privateOther);
            var foreign = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Token));
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(foreign.InnerException).SqlState);
            db.Entry(privateOther).State = EntityState.Detached;
            firstPublic.SetPrimary(true);
            var duplicate = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Token));
            Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(duplicate.InnerException).SqlState);
            db.ChangeTracker.Clear();
            Assert.Single(await db.VehicleImages.Where(image => image.IsPrimary).ToArrayAsync(Token));
        }
        await DeleteAndPurgeAsync(host.Services, owner.Id, first.Id, 2);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            Assert.Equal(secondPublic.Id, (await db.VehicleImages.SingleAsync(Token)).Id);
            Assert.Equal(publicContent.Id, (await db.PublicVehicleImageContents.SingleAsync(Token)).Id);
        }
        await DeleteAndPurgeAsync(host.Services, other.Id, second.Id, 1);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            Assert.Empty(await db.VehicleImages.ToArrayAsync(Token));
            Assert.Empty(await db.PublicVehicleImageContents.ToArrayAsync(Token));
        }
    }

    private static async Task DeleteAndPurgeAsync(IServiceProvider provider, Guid userId, Guid vehicleId, int images)
    {
        await using (var scope = provider.CreateAsyncScope())
        {
            var recycle = scope.ServiceProvider.GetRequiredService<RecycleBinService>();
            var preview = await recycle.PreviewAsync(userId, vehicleId, RecycleKind.Vehicle, vehicleId, Token);
            Assert.NotNull(preview);
            Assert.Equal(images, preview.Counts.Images);
            Assert.True(await recycle.DeleteAsync(userId, vehicleId, RecycleKind.Vehicle, vehicleId, preview.Version, Token));
        }
        await using (var scope = provider.CreateAsyncScope())
        {
            var purge = scope.ServiceProvider.GetRequiredService<RecyclePurgeService>();
            var preview = await purge.PreviewAsync(userId, vehicleId, RecycleKind.Vehicle, vehicleId, Token);
            Assert.NotNull(preview);
            Assert.Equal(images, preview.Counts.Images);
            Assert.True(await purge.PurgeAsync(userId, vehicleId, RecycleKind.Vehicle, vehicleId, preview.Version, Token));
        }
    }
}
