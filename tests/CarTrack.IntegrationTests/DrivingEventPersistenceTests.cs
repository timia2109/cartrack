using CarTrack.Domain.History;
using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class DrivingEventPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
    private static readonly VehicleProfile VehicleProfile = new() { ManufacturerName = "Fiktiver Hersteller", ModelName = "Fiktives Modell" };

    [Fact]
    public async Task PersistsOneMultiDayEventAndRejectsCrossOwnerAndInvalidDateOrDistance()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var owner = CarTrackUser.Create("https://example.invalid/fixture", "fixture-a", null, Now);
        var other = CarTrackUser.Create("https://example.invalid/fixture", "fixture-b", null, Now);
        var vehicle = Vehicle.Create(owner.Id, VehicleProfile, Now);
        var entry = DrivingEvent.Create(owner.Id, vehicle.Id, new DrivingEventProfile
        {
            Date = new HistoricalDate(2025, 6), EndDate = new HistoricalDate(2025, 7, 14),
            StartOdometerKm = 200m, EndOdometerKm = 350m, UsageType = DrivingUsageType.RentalCar,
        }, Now);
        db.AddRange(owner, other, vehicle, entry);
        await db.SaveChangesAsync(CancellationToken);
        db.ChangeTracker.Clear();
        var loaded = await db.DrivingEvents.AsNoTracking().SingleAsync(CancellationToken);
        Assert.Equal(new HistoricalDate(2025, 6), loaded.Date);
        Assert.Equal(new HistoricalDate(2025, 7, 14), loaded.EndDate);
        Assert.Equal(150m, loaded.Distance.Kilometers);
        Assert.Equal(DrivingUsageType.RentalCar, loaded.UsageType);
        var wrongOwner = DrivingEvent.Create(other.Id, vehicle.Id, new DrivingEventProfile(), Now);
        db.Add(wrongOwner);
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
        db.Entry(wrongOwner).State = EntityState.Detached;
        var reversed = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE public."DrivingEvents" SET "EndDateMonth" = 5 WHERE "Id" = {entry.Id}
            """, CancellationToken));
        Assert.Equal(PostgresErrorCodes.CheckViolation, reversed.SqlState);
        var duplicateDistance = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE public."DrivingEvents" SET "ManualDistanceKm" = 50 WHERE "Id" = {entry.Id}
            """, CancellationToken));
        Assert.Equal(PostgresErrorCodes.CheckViolation, duplicateDistance.SqlState);
        Assert.Single(await db.DrivingEvents.AsNoTracking().ToArrayAsync(CancellationToken));
    }
}
