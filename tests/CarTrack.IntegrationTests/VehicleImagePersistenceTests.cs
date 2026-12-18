using CarTrack.Application.RecycleBin;
using CarTrack.Application.Images;
using CarTrack.Domain.Images;
using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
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
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var main = scope.ServiceProvider.GetRequiredService<IMainVehicleImages>();
            var ownerImages = await main.ReadAsync(owner.Id, [first.Id, second.Id], Token);
            Assert.Equal(privateFirst.Id, Assert.Single(ownerImages).Value);
            var otherImages = await main.ReadAsync(other.Id, [first.Id, second.Id], Token);
            Assert.Equal(secondPublic.Id, Assert.Single(otherImages).Value);
            var service = scope.ServiceProvider.GetRequiredService<VehicleImageService>();
            Assert.NotNull(await service.SetPrimaryAsync(owner.Id, first.Id, privateFirst.Id, privateFirst.Version, false, Token));
            Assert.Equal(privateFirst.Id, (await main.ReadAsync(owner.Id, [first.Id], Token))[first.Id]);
            var gallery = await service.ReadAsync(owner.Id, first.Id, Token);
            Assert.NotNull(gallery);
            var publicVersion = gallery.Images.Single(image => image.Id == firstPublic.Id).Version;
            Assert.NotNull(await service.SetPrimaryAsync(owner.Id, first.Id, firstPublic.Id, publicVersion, true, Token));
            Assert.Equal(firstPublic.Id, (await main.ReadAsync(owner.Id, [first.Id], Token))[first.Id]);
        }
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var recycle = scope.ServiceProvider.GetRequiredService<RecycleBinService>();
            var preview = await recycle.PreviewAsync(owner.Id, first.Id, RecycleKind.Vehicle, first.Id, Token);
            Assert.NotNull(preview);
            Assert.True(await recycle.DeleteAsync(owner.Id, first.Id, RecycleKind.Vehicle, first.Id, preview.Version, Token));
        }
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<VehicleImageService>();
            Assert.Null(await service.ReadAsync(owner.Id, first.Id, Token));
            Assert.Null(await service.ReadContentAsync(owner.Id, first.Id, privateFirst.Id, false, Token));
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            var version = await db.Vehicles.Where(vehicle => vehicle.Id == first.Id).Select(vehicle => vehicle.Version).SingleAsync(Token);
            var restore = scope.ServiceProvider.GetRequiredService<RecycleRestorationService>();
            var result = await restore.RestoreAsync(owner.Id, first.Id, RecycleKind.Vehicle, first.Id, version, new RestoreRequest(), Token);
            Assert.NotNull(result);
            Assert.True(result.Restored);
        }
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<VehicleImageService>();
            var gallery = await service.ReadAsync(owner.Id, first.Id, Token);
            Assert.NotNull(gallery);
            Assert.Equal(2, gallery.Images.Count);
            Assert.Equal(firstPublic.Id, gallery.MainImageId);
            Assert.Equal(bytes, await service.ReadContentAsync(owner.Id, first.Id, privateFirst.Id, false, Token));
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

    [Theory]
    [InlineData(20)]
    [InlineData(2)]
    public async Task ImageCountLimitIsEnforcedInsideVehicleTransaction(int limit)
    {
        var connectionString = await postgres.CreateDatabaseAsync(Token);
        await using var host = CarTrackTestHost.Create(connectionString).WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.Configure<VehicleImageOptions>(options => options.MaxImagesPerVehicle = limit);
            services.AddSingleton<IVehicleImageProcessor, FixtureImageProcessor>();
        }));
        using var client = host.CreateClient();
        var now = DateTimeOffset.UtcNow;
        var owner = CarTrackUser.Create("https://example.invalid/fixture", "count-owner", null, now);
        var vehicle = Vehicle.Create(owner.Id, new VehicleProfile { ManufacturerName = "Example", ModelName = "Fixture" }, now);
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "VehicleImages", "fixture.webp"), Token);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            db.AddRange(owner, vehicle);
            await db.SaveChangesAsync(Token);
        }
        async Task<VehicleImageInfo?> AddAsync()
        {
            await using var scope = host.Services.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<VehicleImageService>();
            using var stream = new MemoryStream(bytes);
            return await service.UploadAsync(owner.Id, vehicle.Id, stream, stream.Length, Token);
        }
        for (var index = 0; index < limit - 1; index++)
            Assert.NotNull(await AddAsync());
        // Both uploads can enter before the final slot is consumed. The vehicle transaction serializes writes.
        async Task<bool> TryAddAsync()
        {
            try { return await AddAsync() is not null; }
            catch (VehicleImageException exception)
            {
                Assert.Equal("image_count_limit", exception.Code);
                return false;
            }
        }
        Assert.Single((await Task.WhenAll(TryAddAsync(), TryAddAsync())).Where(saved => saved));
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<VehicleImageService>();
            var gallery = await service.ReadAsync(owner.Id, vehicle.Id, Token);
            Assert.NotNull(gallery);
            Assert.Equal(limit, gallery.Images.Count);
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
