using CarTrack.Application.Sharing;
using CarTrack.Application.History;
using CarTrack.Application.Images;
using CarTrack.Application.RecycleBin;
using CarTrack.Application.Statistics;
using CarTrack.Domain.Images;
using CarTrack.Application.Users;
using CarTrack.Domain.History;
using CarTrack.Domain.Sharing;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class SharingInvitationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task DirectoryAndInvitationLifecycleRemainScopedAndIdempotent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var now = new DateTimeOffset(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
        await using var host = CarTrackTestHost.Create(await postgres.CreateDatabaseAsync(cancellationToken));
        using var client = host.CreateClient();
        await using var seed = host.Services.CreateAsyncScope();
        var users = seed.ServiceProvider.GetRequiredService<IUserProvisioner>();
        var first = await users.ProvisionAsync("https://example.invalid", "person-first", "Example Owner", now,
            cancellationToken, "owner-example");
        var second = await users.ProvisionAsync("https://example.invalid", "person-second", "Example Driver", now,
            cancellationToken, "driver-example");
        var third = await users.ProvisionAsync("https://example.invalid", "person-third", "Example Other", now,
            cancellationToken, "other-example");
        var updated = await users.ProvisionAsync("https://example.invalid", "person-second", "Renamed Driver", now.AddHours(1),
            cancellationToken, "renamed-example");
        await users.ProvisionAsync("https://example.invalid", "person-second", "Stale Driver", now.AddMinutes(1),
            cancellationToken, "stale-example");
        Assert.Equal(second.Id, updated.Id);

        var vehicle = Vehicle.Create(first.Id, new VehicleProfile { ManufacturerName = "Fictional", ModelName = "Coupe",
            Notes = "Fictional private notes", Vin = "FIXTURE42" }, now, confirmHistoricalVin: true);
        var unowned = Vehicle.Create(first.Id, new VehicleProfile { ManufacturerName = "Fictional", ModelName = "Roadster" }, now);
        var period = OwnershipPeriod.Create(first.Id, vehicle.Id, new OwnershipProfile { From = new HistoricalDate(2025, 1, 1) }, now);
        var drive = DrivingEvent.Create(first.Id, vehicle.Id, new DrivingEventProfile { Date = new HistoricalDate(2025, 1, 2),
            ManualDistanceKm = 42, Notes = "Fictional private drive note" }, now);
        var db = seed.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var pictureBytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "VehicleImages", "fixture.webp"), cancellationToken);
        var image = VehicleImage.CreateUpload(first.Id, vehicle.Id, pictureBytes, pictureBytes, 1200, 600, now);
        image.SetPrimary(true);
        db.AddRange(vehicle, unowned, period, drive, image);
        await db.SaveChangesAsync(cancellationToken);

        await using var scope = host.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<ISharingStore>();
        var directory = await store.SearchUsersAsync(first.Id, "EXAMPLE", cancellationToken);
        Assert.DoesNotContain(directory.Users, user => user.Id == first.Id);
        var renamed = Assert.Single(directory.Users, user => user.Id == second.Id);
        Assert.Equal("renamed-example", renamed.UserName);
        Assert.Equal("Renamed Driver", renamed.DisplayName);
        Assert.Empty((await store.SearchUsersAsync(first.Id, "%_", cancellationToken)).Users);
        Assert.Null(await store.CreateAsync(third.Id, new SharingInviteInput(vehicle.Id, second.Id, null), cancellationToken));
        Assert.Null(await store.CreateAsync(first.Id, new SharingInviteInput(unowned.Id, second.Id, null), cancellationToken));

        async Task<Guid?> CreateAsync()
        {
            await using var concurrent = host.Services.CreateAsyncScope();
            return await concurrent.ServiceProvider.GetRequiredService<ISharingStore>().CreateAsync(first.Id,
                new SharingInviteInput(vehicle.Id, second.Id, null), cancellationToken);
        }
        var invitations = await Task.WhenAll(CreateAsync(), CreateAsync());
        var invitationId = Assert.Single(invitations.Distinct())!.Value;
        Assert.Equal(1, await db.SharingInvitations.CountAsync(cancellationToken));
        var pending = Assert.Single((await store.ListAsync(second.Id, 1, 25, cancellationToken)).Invitations);
        Assert.Equal("Incoming", pending.Direction);
        Assert.Null(pending.VehicleId);
        Assert.Empty((await store.ListAsync(third.Id, 1, 25, cancellationToken)).Invitations);
        Assert.False(await store.RespondAsync(third.Id, invitationId, SharingInvitationStatus.Declined, cancellationToken));
        Assert.False(await store.RespondAsync(first.Id, invitationId, SharingInvitationStatus.Declined, cancellationToken));
        Assert.True(await store.RespondAsync(second.Id, invitationId, SharingInvitationStatus.Declined, cancellationToken));
        Assert.True(await store.RespondAsync(second.Id, invitationId, SharingInvitationStatus.Declined, cancellationToken));
        Assert.Equal("Declined", Assert.Single((await store.ListAsync(first.Id, 1, 25, cancellationToken)).Invitations).Status);

        var driveId = await store.CreateAsync(first.Id, new SharingInviteInput(vehicle.Id, second.Id, drive.Id), cancellationToken);
        Assert.NotNull(driveId);
        var invite = Assert.Single((await store.ListAsync(second.Id, 1, 25, cancellationToken)).Invitations,
            item => item.Id == driveId);
        Assert.Equal("Drive", invite.Kind);
        Assert.Equal(42, invite.DistanceKm);
        Assert.Equal(new HistoricalDate(2025, 1, 2), invite.Date);
        await Assert.ThrowsAsync<SharingConflictException>(() => store.CreateAsync(first.Id,
            new SharingInviteInput(vehicle.Id, third.Id, drive.Id), cancellationToken));
        Assert.True(await store.RespondAsync(first.Id, driveId.Value, SharingInvitationStatus.Cancelled, cancellationToken));
        Assert.Equal("Cancelled", Assert.Single((await store.ListAsync(second.Id, 1, 25, cancellationToken)).Invitations,
            item => item.Id == driveId).Status);

        var newOwnership = await CreateAsync();
        Assert.NotNull(newOwnership);
        async Task<Guid?> AcceptAsync(Guid actor)
        {
            await using var concurrent = host.Services.CreateAsyncScope();
            return await concurrent.ServiceProvider.GetRequiredService<ISharingStore>().AcceptAsync(actor,
                newOwnership.Value, concurrent.ServiceProvider.GetRequiredService<ISharingAcceptance>(), cancellationToken);
        }
        Assert.Null(await AcceptAsync(third.Id));
        Assert.Null(await AcceptAsync(first.Id));
        var accepted = await Task.WhenAll(AcceptAsync(second.Id), AcceptAsync(second.Id));
        var recipientVehicle = Assert.Single(accepted.Distinct())!.Value;
        Assert.Equal(recipientVehicle, await AcceptAsync(second.Id));
        var result = await db.Vehicles.AsNoTracking().SingleAsync(row => row.Id == recipientVehicle, cancellationToken);
        Assert.Equal(second.Id, result.UserId);
        Assert.Equal(vehicle.PhysicalVehicleId, result.PhysicalVehicleId);
        Assert.Null(result.Notes);
        Assert.Equal(1, await db.OwnershipPeriods.CountAsync(row => row.UserId == second.Id && row.VehicleId == recipientVehicle, cancellationToken));

        var proposedDrive = await store.CreateAsync(first.Id, new SharingInviteInput(vehicle.Id, third.Id, drive.Id, true, [image.Id]), cancellationToken);
        Assert.NotNull(proposedDrive);
        await using var driverScope = host.Services.CreateAsyncScope();
        var driverStore = driverScope.ServiceProvider.GetRequiredService<ISharingStore>();
        var acceptedDrive = await driverStore.AcceptAsync(third.Id, proposedDrive.Value,
            driverScope.ServiceProvider.GetRequiredService<ISharingAcceptance>(), cancellationToken);
        Assert.NotNull(acceptedDrive);
        var snapshotVehicle = await db.Vehicles.AsNoTracking().SingleAsync(row => row.Id == acceptedDrive.Value, cancellationToken);
        Assert.True(snapshotVehicle.IsHistoricalSnapshot);
        Assert.NotEqual(vehicle.PhysicalVehicleId, snapshotVehicle.PhysicalVehicleId);
        var transferred = Assert.Single(await db.DrivingEvents.AsNoTracking().ToListAsync(cancellationToken));
        Assert.Equal(drive.Id, transferred.Id);
        Assert.Equal(third.Id, transferred.UserId);
        Assert.Equal(snapshotVehicle.Id, transferred.VehicleId);
        Assert.Null(transferred.Notes);
        Assert.Empty(await db.DriveInvitationSnapshots.ToArrayAsync(cancellationToken));
        var chronology = driverScope.ServiceProvider.GetRequiredService<IDrivingEventStore>();
        Assert.Equal(third.Id, Assert.Single((await chronology.ReadActiveAsync(first.Id, vehicle.Id, 0, 25, cancellationToken))!.Events).UserId);
        Assert.Equal(third.Id, Assert.Single((await chronology.ReadActiveAsync(second.Id, recipientVehicle, 0, 25, cancellationToken))!.Events).UserId);
        Assert.Equal(third.Id, Assert.Single((await chronology.ReadActiveAsync(third.Id, snapshotVehicle.Id, 0, 25, cancellationToken))!.Events).UserId);
        Assert.Null(await chronology.FindActiveAsync(first.Id, vehicle.Id, drive.Id, cancellationToken));
        Assert.Null(await chronology.ReadActiveAsync(third.Id, vehicle.Id, 0, 25, cancellationToken));
        var gallery = driverScope.ServiceProvider.GetRequiredService<VehicleImageService>();
        var captured = Assert.Single((await gallery.ReadAsync(third.Id, snapshotVehicle.Id, cancellationToken))!.Images);
        Assert.Equal(pictureBytes, await gallery.ReadContentAsync(third.Id, snapshotVehicle.Id, captured.Id, false, cancellationToken));
        Assert.Null(await gallery.ReadContentAsync(first.Id, snapshotVehicle.Id, captured.Id, false, cancellationToken));
        await using (var coownerScope = host.Services.CreateAsyncScope())
        {
            var otherDrive = DrivingEvent.Create(first.Id, vehicle.Id,
                new DrivingEventProfile { Date = new HistoricalDate(2025, 1, 3), ManualDistanceKm = 55 }, now);
            var coownerDb = coownerScope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            coownerDb.DrivingEvents.Add(otherDrive);
            await coownerDb.SaveChangesAsync(cancellationToken);
            var sharing = coownerScope.ServiceProvider.GetRequiredService<ISharingStore>();
            var coownerInvite = (await sharing.CreateAsync(first.Id, new SharingInviteInput(vehicle.Id, second.Id, otherDrive.Id, true), cancellationToken))!.Value;
            var coownerSnapshotId = (await sharing.AcceptAsync(second.Id, coownerInvite,
                coownerScope.ServiceProvider.GetRequiredService<ISharingAcceptance>(), cancellationToken))!.Value;
            Assert.Equal(coownerSnapshotId, await sharing.AcceptAsync(second.Id, coownerInvite,
                coownerScope.ServiceProvider.GetRequiredService<ISharingAcceptance>(), cancellationToken));
            var live = await coownerDb.Vehicles.AsNoTracking().SingleAsync(row => row.Id == recipientVehicle, cancellationToken);
            var historical = await coownerDb.Vehicles.AsNoTracking().SingleAsync(row => row.Id == coownerSnapshotId, cancellationToken);
            Assert.True(historical.IsHistoricalSnapshot);
            Assert.Equal("FIXTURE42", live.Vin);
            Assert.Null(historical.Vin);
            Assert.Equal(otherDrive.Id, Assert.Single((await chronology.ReadActiveAsync(second.Id, coownerSnapshotId, 0, 25, cancellationToken))!.Events).Id);
            Assert.Equal(2, (await chronology.ReadActiveAsync(second.Id, recipientVehicle, 0, 25, cancellationToken))!.Events.Count);
            var statistics = coownerScope.ServiceProvider.GetRequiredService<IPersonalStatisticsStore>();
            var filter = new StatisticsFilter(null, null, null, null, null, StatisticsOwnershipScope.All);
            var today = coownerScope.ServiceProvider.GetRequiredService<HistoryCalendar>().Today;
            var senderTotals = PersonalStatisticsCalculator.Calculate(await statistics.ReadAsync(first.Id, cancellationToken), filter, today).Totals;
            var coownerTotals = PersonalStatisticsCalculator.Calculate(await statistics.ReadAsync(second.Id, cancellationToken), filter, today).Totals;
            var driverTotals = PersonalStatisticsCalculator.Calculate(await statistics.ReadAsync(third.Id, cancellationToken), filter, today).Totals;
            Assert.Equal(0, senderTotals.DrivingEvents);
            Assert.Equal(1, coownerTotals.DrivingEvents);
            Assert.Equal(55m, coownerTotals.PersonalDistanceKm);
            Assert.Equal(1, driverTotals.DrivingEvents);
            Assert.Equal(42m, driverTotals.PersonalDistanceKm);
        }
        await using (var cleanup = host.Services.CreateAsyncScope())
        {
            var owners = cleanup.ServiceProvider.GetRequiredService<ISharedVehicleOwners>();
            var today = cleanup.ServiceProvider.GetRequiredService<HistoryCalendar>().Today;
            Assert.True(await owners.EndAsync(second.Id, recipientVehicle, new HistoricalDate(today.Year, today.Month, today.Day), cancellationToken));
            var recycling = cleanup.ServiceProvider.GetRequiredService<RecycleBinService>();
            var preview = (await recycling.PreviewAsync(first.Id, vehicle.Id, RecycleKind.Vehicle, vehicle.Id, cancellationToken))!;
            Assert.True(await recycling.DeleteAsync(first.Id, vehicle.Id, preview.Kind, preview.Id, preview.Version, cancellationToken));
            var purge = cleanup.ServiceProvider.GetRequiredService<RecyclePurgeService>();
            var purgePreview = (await purge.PreviewAsync(first.Id, vehicle.Id, RecycleKind.Vehicle, vehicle.Id, cancellationToken))!;
            Assert.True(await purge.PurgeAsync(first.Id, vehicle.Id, purgePreview.Kind, purgePreview.Id, purgePreview.Version, cancellationToken));
        }
        Assert.Equal(pictureBytes, await gallery.ReadContentAsync(third.Id, snapshotVehicle.Id, captured.Id, false, cancellationToken));
        Assert.Equal(drive.Id, Assert.Single((await chronology.ReadActiveAsync(third.Id, snapshotVehicle.Id, 0, 25, cancellationToken))!.Events).Id);
    }
}
