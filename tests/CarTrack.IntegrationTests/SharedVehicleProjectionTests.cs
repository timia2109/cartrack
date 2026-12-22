using CarTrack.Application.History;
using CarTrack.Application.Images;
using CarTrack.Application.Plates;
using CarTrack.Application.RecycleBin;
using CarTrack.Application.Sharing;
using CarTrack.Application.Vehicles;
using CarTrack.Domain.History;
using CarTrack.Domain.Images;
using CarTrack.Domain.Plates;
using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class SharedVehicleProjectionTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SharedMembersUpdateCommonResourcesAndDepartWithAnIndependentSnapshot()
    {
        var now = DateTimeOffset.UtcNow;
        var clock = new AdvanceableClock(now);
        await using var host = CarTrackTestHost.Create(await postgres.CreateDatabaseAsync(Token))
            .WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var client = host.CreateClient();
        await using var seed = host.Services.CreateAsyncScope();
        var db = seed.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var first = CarTrackUser.Create("https://example.invalid", "fixture-a", "Example first", now);
        var second = CarTrackUser.Create("https://example.invalid", "fixture-b", "Example second", now);
        var outsider = CarTrackUser.Create("https://example.invalid", "fixture-c", "Example outsider", now);
        var profile = new VehicleProfile { ManufacturerName = "Example", ModelName = "Fixture", Color = "Blue", Vin = "FIXTURE42", Nickname = "First private", Notes = "First note" };
        var original = Vehicle.Create(first.Id, profile, now, true);
        var period = OwnershipPeriod.Create(first.Id, original.Id, new OwnershipProfile { From = new HistoricalDate(2020, 1, 1) }, now);
        var reading = OdometerReading.Create(first.Id, period.Id, new OdometerReadingProfile(1000, OdometerReadingKind.Takeover, new HistoricalDate(2020, 1, 1)), now);
        var plate = LicensePlate.Create(first.Id, PlateNumber.FromInput("DE", "ZZ-FX 11"));
        var assignment = PlateAssignment.Create(first.Id, original.Id, plate.Id, new PlateAssignmentProfile
        { ValidFrom = new HistoricalDate(2020, 1, 1), IsPrimary = true }, now);
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "VehicleImages", "fixture.webp"), Token);
        var picture = VehicleImage.CreateUpload(first.Id, original.Id, bytes, bytes, 1200, 600, now);
        picture.SetPrimary(true);
        db.AddRange(first, second, outsider, original, period, reading, plate, assignment, picture,
            VehicleTechnicalDetails.Create(first.Id, original.Id, new TechnicalProfile { PowerKw = 80 }));
        await db.SaveChangesAsync(Token);
        Guid alias;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<ISharingStore>();
            var invite = await store.CreateAsync(first.Id, new SharingInviteInput(original.Id, second.Id, null), Token);
            Assert.NotNull(invite);
            alias = (await store.AcceptAsync(second.Id, invite.Value, scope.ServiceProvider.GetRequiredService<ISharingAcceptance>(), Token))!.Value;
        }
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var vehicles = scope.ServiceProvider.GetRequiredService<VehicleService>();
            var joined = await vehicles.FindActiveAsync(second.Id, alias, Token);
            Assert.NotNull(joined);
            Assert.Null(joined.Notes);
            Assert.Null(joined.Nickname);
            Assert.Null(await vehicles.FindActiveAsync(second.Id, original.Id, Token));
            Assert.Null(await vehicles.FindActiveAsync(outsider.Id, alias, Token));
            Assert.NotNull(await vehicles.UpdateAsync(second.Id, alias, joined.Version, joined.GetProfile() with
            { Color = "Red", Nickname = "Second private", Notes = "Second note" }, true, Token));
        }
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var vehicles = scope.ServiceProvider.GetRequiredService<VehicleService>();
            var current = await vehicles.FindActiveAsync(first.Id, original.Id, Token);
            Assert.Equal("Red", current?.Color);
            Assert.Equal("First private", current?.Nickname);
            Assert.Equal("First note", current?.Notes);
            var technical = scope.ServiceProvider.GetRequiredService<VehicleTechnicalDetailsService>();
            var secondDetails = (await technical.FindAsync(second.Id, alias, Token))!;
            Assert.Equal(80, secondDetails.PowerKw);
            Assert.NotNull(await technical.WriteAsync(second.Id, alias, secondDetails.Version, secondDetails.GetProfile() with { PowerKw = 120 }, Token));
            var firstDetails = await technical.FindAsync(first.Id, original.Id, Token);
            Assert.Equal(120, firstDetails?.PowerKw);
        }
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var gallery = scope.ServiceProvider.GetRequiredService<VehicleImageService>();
            var sharedPicture = Assert.Single((await gallery.ReadAsync(second.Id, alias, Token))!.Images);
            Assert.NotEqual(picture.Id, sharedPicture.Id);
            Assert.Equal(bytes, await gallery.ReadContentAsync(second.Id, alias, sharedPicture.Id, false, Token));
            Assert.Null(await gallery.ReadContentAsync(second.Id, alias, picture.Id, false, Token));
            Assert.NotNull(await gallery.SetPrimaryAsync(second.Id, alias, sharedPicture.Id, sharedPicture.Version, false, Token));
            Assert.False(Assert.Single((await gallery.ReadAsync(first.Id, original.Id, Token))!.Images).IsPrimary);
            var plates = scope.ServiceProvider.GetRequiredService<PlateService>();
            Assert.Equal("ZZ-FX 11", Assert.Single((await plates.ReadAssignmentsAsync(second.Id, alias, Token))!).Plate.DisplayValue);
            var changed = await plates.WriteAssignmentAsync(second.Id, alias, null, null, new PlateSelection(null, "DE", "ZZ-FX 22"),
                new PlateAssignmentProfile { ValidFrom = new HistoricalDate(2021, 1, 1), IsPrimary = true }, null, null, Token);
            Assert.NotNull(changed);
            var sharedAssignments = (await plates.ReadAssignmentsAsync(first.Id, original.Id, Token))!;
            Assert.Equal("ZZ-FX 22", Assert.Single(sharedAssignments, row => row.Assignment.IsPrimary).Plate.DisplayValue);
        }
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var odometer = scope.ServiceProvider.GetRequiredService<VehicleOdometerService>();
            Assert.Equal(1000, (await odometer.ReadAsync(second.Id, alias, Token))?.Kilometers);
            var recorded = await odometer.WriteAsync(second.Id, alias, new VehicleOdometerInput(Guid.CreateVersion7(), 3000, now.AddMinutes(-2)), Token);
            Assert.Equal(3000, recorded?.Kilometers);
            Assert.Equal(3000, (await odometer.ReadAsync(first.Id, original.Id, Token))?.Kilometers);
            var recycle = scope.ServiceProvider.GetRequiredService<RecycleBinService>();
            var preview = await recycle.PreviewAsync(first.Id, original.Id, RecycleKind.Vehicle, original.Id, Token);
            if (preview is not null)
                await Assert.ThrowsAsync<RecycleVersionConflictException>(() => recycle.DeleteAsync(first.Id, original.Id, RecycleKind.Vehicle, original.Id, preview.Version, Token));
        }
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var gallery = scope.ServiceProvider.GetRequiredService<VehicleImageService>();
            var image = Assert.Single((await gallery.ReadAsync(second.Id, alias, Token))!.Images);
            Assert.True(await gallery.RemoveAsync(second.Id, alias, image.Id, image.Version, Token));
            Assert.Empty((await gallery.ReadAsync(first.Id, original.Id, Token))!.Images);
            Assert.Null(await gallery.ReadContentAsync(second.Id, alias, image.Id, false, Token));
            var recycle = scope.ServiceProvider.GetRequiredService<RecycleBinService>();
            var deleted = Assert.Single((await recycle.ReadAsync(first.Id, 0, 25, Token)).Entries);
            Assert.Equal(RecycleKind.VehicleImage, deleted.Kind);
            Assert.Empty((await recycle.ReadAsync(outsider.Id, 0, 25, Token)).Entries);
            var restore = scope.ServiceProvider.GetRequiredService<RecycleRestorationService>();
            Assert.True((await restore.RestoreAsync(first.Id, original.Id, deleted.Kind, deleted.Id, deleted.Version, new RestoreRequest(), Token))!.Restored);
            Assert.Equal(bytes, await gallery.ReadContentAsync(second.Id, alias, image.Id, false, Token));
            Assert.Empty((await recycle.ReadAsync(second.Id, 0, 25, Token)).Entries);
        }
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var plates = scope.ServiceProvider.GetRequiredService<PlateService>();
            var assignmentToDelete = Assert.Single((await plates.ReadAssignmentsAsync(second.Id, alias, Token))!, row => !row.Assignment.IsPrimary);
            var recycle = scope.ServiceProvider.GetRequiredService<RecycleBinService>();
            var preview = (await recycle.PreviewAsync(second.Id, alias, RecycleKind.PlateAssignment, assignmentToDelete.Assignment.Id, Token))!;
            Assert.True(await recycle.DeleteAsync(second.Id, alias, preview.Kind, preview.Id, preview.Version, Token));
            Assert.Single((await plates.ReadAssignmentsAsync(first.Id, original.Id, Token))!);
            var deleted = Assert.Single((await recycle.ReadAsync(first.Id, 0, 25, Token)).Entries);
            var purge = scope.ServiceProvider.GetRequiredService<RecyclePurgeService>();
            var purgePreview = (await purge.PreviewAsync(first.Id, original.Id, deleted.Kind, deleted.Id, Token))!;
            Assert.True(await purge.PurgeAsync(first.Id, original.Id, deleted.Kind, deleted.Id, purgePreview.Version, Token));
            Assert.Empty((await recycle.ReadAsync(second.Id, 0, 25, Token)).Entries);
        }
        async Task<Guid> AddSharedPictureAsync()
        {
            await using var scope = host.Services.CreateAsyncScope();
            var historyLock = scope.ServiceProvider.GetRequiredService<IVehicleHistoryLock>();
            await using var transaction = await historyLock.TryLockAsync(first.Id, original.Id, Token);
            Assert.NotNull(transaction);
            var images = scope.ServiceProvider.GetRequiredService<IVehicleImageStore>();
            var extra = VehicleImage.CreateUpload(first.Id, original.Id, bytes, bytes, 1200, 600, now);
            images.Add(extra);
            await images.SaveAsync(Token);
            await transaction.CommitAsync(Token);
            return extra.Id;
        }
        var extraImageId = await AddSharedPictureAsync();
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var gallery = scope.ServiceProvider.GetRequiredService<VehicleImageService>();
            var extra = Assert.Single((await gallery.ReadAsync(first.Id, original.Id, Token))!.Images, image => image.Id == extraImageId);
            Assert.True(await gallery.RemoveAsync(first.Id, original.Id, extra.Id, extra.Version, Token));
            var recycle = scope.ServiceProvider.GetRequiredService<RecycleBinService>();
            var deleted = Assert.Single((await recycle.ReadAsync(second.Id, 0, 25, Token)).Entries);
            var purge = scope.ServiceProvider.GetRequiredService<RecyclePurgeService>();
            var preview = (await purge.PreviewAsync(second.Id, alias, deleted.Kind, deleted.Id, Token))!;
            Assert.True(await purge.PurgeAsync(second.Id, alias, preview.Kind, preview.Id, preview.Version, Token));
            Assert.Empty((await recycle.ReadAsync(first.Id, 0, 25, Token)).Entries);
        }
        extraImageId = await AddSharedPictureAsync();
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var gallery = scope.ServiceProvider.GetRequiredService<VehicleImageService>();
            var extra = Assert.Single((await gallery.ReadAsync(first.Id, original.Id, Token))!.Images, image => image.Id == extraImageId);
            Assert.True(await gallery.RemoveAsync(first.Id, original.Id, extra.Id, extra.Version, Token));
        }
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var owners = scope.ServiceProvider.GetRequiredService<ISharedVehicleOwners>();
            Assert.Equal(2, (await owners.ReadAsync(second.Id, alias, Token))?.Owners.Count);
            var today = scope.ServiceProvider.GetRequiredService<HistoryCalendar>().Today;
            var endDay = today.AddDays(1);
            Assert.True(await owners.EndAsync(second.Id, alias, new HistoricalDate(endDay.Year, endDay.Month, endDay.Day), Token));
            Assert.True((await owners.ReadAsync(second.Id, alias, Token))!.IsCurrentOwner);
            clock.Advance(TimeSpan.FromDays(2));
            var recycle = scope.ServiceProvider.GetRequiredService<RecycleBinService>();
            Assert.Empty((await recycle.ReadAsync(second.Id, 0, 25, Token)).Entries);
            Assert.Single((await recycle.ReadAsync(first.Id, 0, 25, Token)).Entries);
            Assert.False((await owners.ReadAsync(second.Id, alias, Token))!.IsCurrentOwner);
            Assert.Single((await owners.ReadAsync(first.Id, original.Id, Token))!.Owners);
        }
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var vehicles = scope.ServiceProvider.GetRequiredService<VehicleService>();
            var current = (await vehicles.FindActiveAsync(first.Id, original.Id, Token))!;
            var former = (await vehicles.FindActiveAsync(second.Id, alias, Token))!;
            Assert.True(former.IsHistoricalSnapshot);
            Assert.NotEqual(current.PhysicalVehicleId, former.PhysicalVehicleId);
            Assert.NotNull(await vehicles.UpdateAsync(first.Id, original.Id, current.Version, current.GetProfile() with { Color = "Green" }, true, Token));
            await Assert.ThrowsAsync<VehicleValidationException>(() => vehicles.UpdateAsync(second.Id, alias, former.Version, former.GetProfile() with { Color = "Green" }, true, Token));
            Assert.Equal("Red", (await vehicles.FindActiveAsync(second.Id, alias, Token))?.Color);
            var odometer = scope.ServiceProvider.GetRequiredService<VehicleOdometerService>();
            Assert.Equal(3000, (await odometer.ReadAsync(second.Id, alias, Token))?.Kilometers);
            Assert.Equal(4000, (await odometer.WriteAsync(first.Id, original.Id, new VehicleOdometerInput(Guid.CreateVersion7(), 4000, now.AddMinutes(-1)), Token))?.Kilometers);
            Assert.Equal(3000, (await odometer.ReadAsync(second.Id, alias, Token))?.Kilometers);
            var gallery = scope.ServiceProvider.GetRequiredService<VehicleImageService>();
            var live = Assert.Single((await gallery.ReadAsync(first.Id, original.Id, Token))!.Images);
            Assert.True(await gallery.RemoveAsync(first.Id, original.Id, live.Id, live.Version, Token));
            Assert.Single((await gallery.ReadAsync(second.Id, alias, Token))!.Images);
        }
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RetrospectiveDepartureRequiresExplicitProfileChoiceAndKeepsOnlyDatedFacts(bool confirmProfile)
    {
        var now = new DateTimeOffset(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var clock = new AdvanceableClock(now);
        await using var host = CarTrackTestHost.Create(await postgres.CreateDatabaseAsync(Token))
            .WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var client = host.CreateClient();
        var owner = CarTrackUser.Create("https://example.invalid", "retro-owner", "Owner", now);
        var former = CarTrackUser.Create("https://example.invalid", "retro-former", "Former", now);
        var vehicle = Vehicle.Create(owner.Id, new VehicleProfile { ManufacturerName = "Example", ModelName = "Fixture", Color = "Blue" }, now);
        var period = OwnershipPeriod.Create(owner.Id, vehicle.Id, new OwnershipProfile { From = new HistoricalDate(2024, 1, 1) }, now);
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "VehicleImages", "fixture.webp"), Token);
        var image = VehicleImage.CreateUpload(owner.Id, vehicle.Id, bytes, bytes, 1200, 600, now);
        var anotherImage = VehicleImage.CreateUpload(owner.Id, vehicle.Id, bytes, bytes, 1200, 600, now);
        Guid alias;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            db.AddRange(owner, former, vehicle, period, image, anotherImage, VehicleTechnicalDetails.Create(owner.Id, vehicle.Id, new TechnicalProfile { PowerKw = 120 }));
            await db.SaveChangesAsync(Token);
            var plates = scope.ServiceProvider.GetRequiredService<PlateService>();
            Assert.NotNull(await plates.WriteAssignmentAsync(owner.Id, vehicle.Id, null, null, new PlateSelection(null, "DE", "ZZ-RH 1"),
                new PlateAssignmentProfile { ValidFrom = new HistoricalDate(2024, 1, 1) }, null, null, Token));
            var odometer = scope.ServiceProvider.GetRequiredService<VehicleOdometerService>();
            Assert.NotNull(await odometer.WriteAsync(owner.Id, vehicle.Id, new VehicleOdometerInput(Guid.CreateVersion7(), 1000, now), Token));
            var sharing = scope.ServiceProvider.GetRequiredService<ISharingStore>();
            var invite = (await sharing.CreateAsync(owner.Id, new SharingInviteInput(vehicle.Id, former.Id, null), Token))!.Value;
            alias = (await sharing.AcceptAsync(former.Id, invite, scope.ServiceProvider.GetRequiredService<ISharingAcceptance>(), Token))!.Value;
        }
        clock.Advance(TimeSpan.FromDays(3));
        var departureDate = new HistoricalDate(2025, 1, 2);
        Guid localImageId;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var plates = scope.ServiceProvider.GetRequiredService<PlateService>();
            Assert.NotNull(await plates.WriteAssignmentAsync(owner.Id, vehicle.Id, null, null, new PlateSelection(null, "DE", "ZZ-RH 2"),
                new PlateAssignmentProfile { ValidFrom = new HistoricalDate(2025, 1, 3) }, null, null, Token));
            var odometer = scope.ServiceProvider.GetRequiredService<VehicleOdometerService>();
            Assert.NotNull(await odometer.WriteAsync(owner.Id, vehicle.Id, new VehicleOdometerInput(Guid.CreateVersion7(), 2000, clock.GetUtcNow()), Token));
            var gallery = scope.ServiceProvider.GetRequiredService<VehicleImageService>();
            localImageId = (await gallery.ReadAsync(former.Id, alias, Token))!.Images.First().Id;
            var service = scope.ServiceProvider.GetRequiredService<VehicleService>();
            var personal = (await service.FindActiveAsync(former.Id, alias, Token))!;
            Assert.NotNull(await service.UpdateAsync(former.Id, alias, personal.Version, personal.GetProfile() with { Notes = "Personal note" }, false, Token));
        }
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var ownership = scope.ServiceProvider.GetRequiredService<OwnershipService>();
            var current = Assert.Single((await ownership.ReadActiveAsync(former.Id, alias, 0, 25, Token))!.Periods).Period;
            var failure = await Assert.ThrowsAsync<SharingConflictException>(() => ownership.WritePeriodAsync(former.Id, alias, current.Id,
                current.Version, current.GetProfile() with { Status = OwnershipStatus.Ended, Until = departureDate }, null, null, Token));
            Assert.Equal("shared_ownership_historical_confirmation_required", failure.Code);
        }
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var owners = scope.ServiceProvider.GetRequiredService<ISharedVehicleOwners>();
            var missing = await Assert.ThrowsAsync<SharingConflictException>(() => owners.EndAsync(former.Id, alias, departureDate, Token));
            Assert.Equal("shared_ownership_historical_confirmation_required", missing.Code);
            if (confirmProfile)
                await Assert.ThrowsAsync<SharingConflictException>(() => owners.EndAsync(former.Id, alias, departureDate, Token, true, [image.Id]));
            Assert.Equal(2, (await owners.ReadAsync(former.Id, alias, Token))!.Owners.Count);
            Assert.True(await owners.EndAsync(former.Id, alias, departureDate, Token, confirmProfile, confirmProfile ? [localImageId] : []));
        }
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var vehicles = scope.ServiceProvider.GetRequiredService<VehicleService>();
            var live = (await vehicles.FindActiveAsync(owner.Id, vehicle.Id, Token))!;
            var snapshot = (await vehicles.FindActiveAsync(former.Id, alias, Token))!;
            Assert.True(snapshot.IsHistoricalSnapshot);
            Assert.NotEqual(live.PhysicalVehicleId, snapshot.PhysicalVehicleId);
            Assert.Equal("Blue", live.Color);
            Assert.Equal(confirmProfile ? "Blue" : null, snapshot.Color);
            Assert.Equal("Personal note", snapshot.Notes);
            var technical = scope.ServiceProvider.GetRequiredService<VehicleTechnicalDetailsService>();
            Assert.Equal(120, (await technical.FindAsync(owner.Id, vehicle.Id, Token))?.PowerKw);
            Assert.Equal(confirmProfile ? 120 : (decimal?)null, (await technical.FindAsync(former.Id, alias, Token))?.PowerKw);
            var gallery = scope.ServiceProvider.GetRequiredService<VehicleImageService>();
            Assert.Equal(2, (await gallery.ReadAsync(owner.Id, vehicle.Id, Token))!.Images.Count);
            Assert.Equal(confirmProfile ? 1 : 0, (await gallery.ReadAsync(former.Id, alias, Token))!.Images.Count);
            var plates = scope.ServiceProvider.GetRequiredService<PlateService>();
            Assert.Equal(2, (await plates.ReadAssignmentsAsync(owner.Id, vehicle.Id, Token))!.Count);
            Assert.Equal("ZZ-RH 1", Assert.Single((await plates.ReadAssignmentsAsync(former.Id, alias, Token))!).Plate.DisplayValue);
            var odometer = scope.ServiceProvider.GetRequiredService<VehicleOdometerService>();
            Assert.Equal(2000, (await odometer.ReadAsync(owner.Id, vehicle.Id, Token))?.Kilometers);
            Assert.Equal(1000, (await odometer.ReadAsync(former.Id, alias, Token))?.Kilometers);
        }
    }

    private sealed class AdvanceableClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset current = now;
        public override DateTimeOffset GetUtcNow() => current;
        public void Advance(TimeSpan amount) => current += amount;
    }

}
