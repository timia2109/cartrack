using CarTrack.Application.History;
using CarTrack.Domain.History;
using CarTrack.Domain.Plates;
using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class TimelinePlateTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task TimelineChoosesOnlyContextualPlatesForTheCurrentAccount()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = CarTrackTestHost.Create(await postgres.CreateDatabaseAsync(cancellationToken));
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var store = scope.ServiceProvider.GetRequiredService<IHistoryOverviewStore>();
        var now = new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
        var user = CarTrackUser.Create("https://example.invalid", "fixture-one", null, now);
        var foreign = CarTrackUser.Create("https://example.invalid", "fixture-two", null, now);
        var profile = new VehicleProfile { ManufacturerName = "Example", ModelName = "Fixture" };
        var vehicle = Vehicle.Create(user.Id, profile, now);
        var foreignVehicle = Vehicle.Create(foreign.Id, profile, now);
        var older = LicensePlate.Create(user.Id, PlateNumber.FromInput("DE", "ZZ-FX 11"));
        var newer = LicensePlate.Create(user.Id, PlateNumber.FromInput("DE", "ZZ-FX 22"));
        var secondary = LicensePlate.Create(user.Id, PlateNumber.FromInput("DE", "ZZ-FX 33"));
        db.AddRange(user, foreign, vehicle, foreignVehicle, older, newer, secondary);
        HistoricalDate Date(int month, int? day = null) => new(2025, month, day);
        PlateAssignment Assign(LicensePlate plate, HistoricalDate from, HistoricalDate? until, bool isPrimary) =>
            PlateAssignment.Create(user.Id, vehicle.Id, plate.Id, new PlateAssignmentProfile
            { ValidFrom = from, ValidUntil = until, IsPrimary = isPrimary }, now);
        db.AddRange(Assign(older, Date(1, 1), Date(6, 30), true), Assign(newer, Date(7, 1), null, true),
            Assign(secondary, Date(7, 1), null, false));
        DrivingEvent Drive(HistoricalDate? from, HistoricalDate? until = null) =>
            DrivingEvent.Create(user.Id, vehicle.Id, new DrivingEventProfile { Date = from, EndDate = until }, now);
        var past = Drive(Date(3));
        var current = Drive(Date(8, 1), Date(8, 5));
        var changeover = Drive(Date(6, 29), Date(7, 1));
        var imprecise = Drive(new HistoricalDate(2025));
        var before = Drive(new HistoricalDate(2024));
        var undated = Drive(null);
        var observed = Drive(null);
        var ambiguous = Drive(Date(8));
        db.AddRange(past, current, changeover, imprecise, before, undated, observed, ambiguous,
            DrivingEvent.Create(foreign.Id, foreignVehicle.Id, new DrivingEventProfile { Date = Date(8) }, now));
        db.AddRange(PlateObservation.Create(user.Id, observed.Id, secondary.Id, now),
            PlateObservation.Create(user.Id, ambiguous.Id, older.Id, now), PlateObservation.Create(user.Id, ambiguous.Id, newer.Id, now));
        await db.SaveChangesAsync(cancellationToken);

        var rows = (await store.ReadTimelineAsync(user.Id, DateOnly.FromDateTime(now.DateTime), null, null, 0, 25, cancellationToken))
            .Entries.ToDictionary(row => row.Id);
        Assert.Equal(8, rows.Count);
        Assert.Equal(older.Id, rows[past.Id].Plate?.Id);
        Assert.Equal(newer.Id, rows[current.Id].Plate?.Id);
        Assert.True(rows[current.Id].Plate?.IsPrimary);
        Assert.Null(rows[changeover.Id].Plate);
        Assert.Null(rows[imprecise.Id].Plate);
        Assert.Null(rows[before.Id].Plate);
        Assert.Null(rows[undated.Id].Plate);
        Assert.Equal(secondary.Id, rows[observed.Id].Plate?.Id);
        Assert.Null(rows[ambiguous.Id].Plate);
        var outside = await store.ReadTimelineAsync(foreign.Id, DateOnly.FromDateTime(now.DateTime), null, null, 0, 25, cancellationToken);
        Assert.Null(Assert.Single(outside.Entries).Plate);
    }
}
