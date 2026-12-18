using CarTrack.Domain.History;
using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class OwnershipPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
    private static readonly VehicleProfile VehicleProfile = new() { ManufacturerName = "Fiktiver Hersteller", ModelName = "Fiktives Modell" };

    [Fact]
    public async Task PersistsConfirmedTransitionAndReadingsWithOwnerAndEndpointConstraints()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var owner = CarTrackUser.Create("https://example.invalid/fixture", "fixture-a", null, Now);
        var other = CarTrackUser.Create("https://example.invalid/fixture", "fixture-b", null, Now);
        var vehicle = Vehicle.Create(owner.Id, VehicleProfile, Now);
        var otherVehicle = Vehicle.Create(other.Id, VehicleProfile, Now);
        var day = new HistoricalDate(2025, 6, 15);
        var previous = OwnershipPeriod.Create(owner.Id, vehicle.Id, new OwnershipProfile
        {
            From = new HistoricalDate(2023), Until = day, Status = OwnershipStatus.Ended, Type = OwnershipType.Leasing,
        }, Now);
        var next = OwnershipPeriod.Create(owner.Id, vehicle.Id, new OwnershipProfile { From = day, Type = OwnershipType.Ownership }, Now,
            new OwnershipTransition(previous.Id, day.Earliest));
        var takeover = OdometerReading.Create(owner.Id, next.Id, new OdometerReadingProfile(35000, OdometerReadingKind.Takeover, day), Now);
        var intermediate = OdometerReading.Create(owner.Id, next.Id, new OdometerReadingProfile(82500, OdometerReadingKind.Intermediate, new HistoricalDate(2026, 12)), Now);
        db.AddRange(owner, other, vehicle, otherVehicle, previous, next, takeover, intermediate);
        await db.SaveChangesAsync(CancellationToken);
        db.ChangeTracker.Clear();
        var period = await db.OwnershipPeriods.AsNoTracking().SingleAsync(row => row.Id == next.Id, CancellationToken);
        var readings = await db.OdometerReadings.AsNoTracking().ToArrayAsync(CancellationToken);
        Assert.Equal(previous.Id, period.TransitionFromPeriodId);
        Assert.Equal(day.Earliest, period.TransitionOn);
        Assert.Equal(47500m, OwnershipMileage.Calculate(period, readings, new DateOnly(2026, 12, 18)).Kilometers);
        Assert.Equal(new HistoricalDate(2026, 12), readings.Single(row => row.Id == intermediate.Id).Date);
        var wrongOwner = OdometerReading.Create(other.Id, next.Id, new OdometerReadingProfile(100, OdometerReadingKind.Intermediate, null), Now);
        db.Add(wrongOwner);
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
        db.Entry(wrongOwner).State = EntityState.Detached;
        var duplicate = OdometerReading.Create(owner.Id, next.Id, new OdometerReadingProfile(100, OdometerReadingKind.Takeover, null), Now);
        db.Add(duplicate);
        failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
        db.Entry(duplicate).State = EntityState.Detached;
        var alienTransition = OwnershipPeriod.Create(other.Id, otherVehicle.Id, new OwnershipProfile { From = day }, Now,
            new OwnershipTransition(previous.Id, day.Earliest));
        db.Add(alienTransition);
        failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
    }
}
