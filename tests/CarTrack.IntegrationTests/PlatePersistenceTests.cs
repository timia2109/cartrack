using CarTrack.Domain.History;
using CarTrack.Domain.Plates;
using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class PlatePersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
    private static readonly VehicleProfile VehicleProfile = new() { ManufacturerName = "Fiktiver Hersteller", ModelName = "Fiktives Modell" };

    [Fact]
    public async Task CanonicalIdentityIsUniquePerOwnerAndAmbiguousSearchValuesStaySeparate()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var first = User("fixture-a");
        var second = User("fixture-b");
        var plate = LicensePlate.Create(first.Id, PlateNumber.FromInput("DE", "AB-C 123"));
        var otherBoundary = LicensePlate.Create(first.Id, PlateNumber.FromInput("DE", "A-BC 123"));
        var ambiguousA = LicensePlate.Create(first.Id, PlateNumber.FromInput("DE", "ABC123"));
        var ambiguousB = LicensePlate.Create(first.Id, PlateNumber.FromInput("DE", "ABC123"));
        var otherOwner = LicensePlate.Create(second.Id, PlateNumber.FromInput("DE", "AB-C 123"));
        db.AddRange(first, second, plate, otherBoundary, ambiguousA, ambiguousB, otherOwner);
        await db.SaveChangesAsync(CancellationToken);
        Assert.Equal(4, await db.LicensePlates.CountAsync(row => row.UserId == first.Id && row.NormalizedValue == "ABC123", CancellationToken));
        var duplicate = LicensePlate.Create(first.Id, PlateNumber.FromInput("DE", "ab c123"));
        db.Add(duplicate);
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
    }

    [Fact]
    public async Task ConfirmedIntervalsAndObservationsUseSeparateOwnerScopedReferences()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var owner = User("fixture-a");
        var other = User("fixture-b");
        var vehicle = Vehicle.Create(owner.Id, VehicleProfile, Now);
        var otherVehicle = Vehicle.Create(other.Id, VehicleProfile, Now);
        var plate = LicensePlate.Create(owner.Id, PlateNumber.FromInput("DE", "AB-C 123"));
        var otherPlate = LicensePlate.Create(other.Id, PlateNumber.FromInput("DE", "ZZ-Z 999"));
        var drive = DrivingEvent.Create(owner.Id, vehicle.Id, new DrivingEventProfile { Date = new HistoricalDate(2025, 6) }, Now);
        var observation = PlateObservation.Create(owner.Id, drive.Id, plate.Id, Now);
        var assignment = PlateAssignment.Create(owner.Id, vehicle.Id, plate.Id, new PlateAssignmentProfile
        {
            ValidFrom = new HistoricalDate(2025, 6), ValidUntil = new HistoricalDate(2026),
        }, Now);
        db.AddRange(owner, other, vehicle, otherVehicle, plate, otherPlate, drive, observation, assignment);
        await db.SaveChangesAsync(CancellationToken);
        db.ChangeTracker.Clear();
        Assert.Equal(new HistoricalDate(2025, 6), (await db.PlateAssignments.AsNoTracking().SingleAsync(CancellationToken)).ValidFrom);
        Assert.Equal(drive.Id, (await db.PlateObservations.AsNoTracking().SingleAsync(CancellationToken)).DrivingEventId);
        var wrongAssignment = PlateAssignment.Create(other.Id, otherVehicle.Id, plate.Id, new PlateAssignmentProfile { ValidFrom = new HistoricalDate(2020) }, Now);
        db.Add(wrongAssignment);
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
        db.Entry(wrongAssignment).State = EntityState.Detached;
        var wrongObservation = PlateObservation.Create(other.Id, drive.Id, otherPlate.Id, Now);
        db.Add(wrongObservation);
        failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
    }

    private static CarTrackUser User(string subject) => CarTrackUser.Create("https://example.invalid/fixture", subject, null, Now);
}
