using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class TechnicalDetailsPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task PersistsIndependentCategoriesAndEnforcesOwnershipAndMeasurements()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var connectionString = await postgres.CreateDatabaseAsync(cancellation);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var now = DateTimeOffset.UtcNow;
        var owner = CarTrackUser.Create("https://example.invalid/fixture", "source", null, now);
        var other = CarTrackUser.Create("https://example.invalid/fixture", "other", null, now);
        var profile = new VehicleProfile { ManufacturerName = "Example", ModelName = "Fixture" };
        var vehicle = Vehicle.Create(owner.Id, profile, now);
        var second = Vehicle.Create(owner.Id, profile, now);
        var details = VehicleTechnicalDetails.Create(owner.Id, vehicle.Id, new TechnicalProfile
        {
            PowertrainType = PowertrainType.PlugInHybrid, EnergySources = [EnergySource.Gasoline, EnergySource.Electricity],
            PowerKw = 102.75m, OtherTransmissionDescription = "Experimental", Transmission = TransmissionType.Other,
        });
        db.AddRange(owner, other, vehicle, second, details);
        await db.SaveChangesAsync(cancellation);
        db.ChangeTracker.Clear();
        var persisted = await db.VehicleTechnicalDetails.SingleAsync(cancellation);
        Assert.Equal(102.75m, persisted.PowerKw);
        Assert.Equal([EnergySource.Gasoline, EnergySource.Electricity], persisted.EnergySources);
        Assert.Null(persisted.DriveType);
        Assert.Equal("Experimental", persisted.OtherTransmissionDescription);
        persisted.Change(persisted.GetProfile() with { EnergySources = [EnergySource.Other], OtherEnergySourceDescription = "Experimental" });
        await db.SaveChangesAsync(cancellation);
        db.ChangeTracker.Clear();
        persisted = await db.VehicleTechnicalDetails.SingleAsync(cancellation);
        Assert.Equal([EnergySource.Other], persisted.EnergySources);
        Assert.Equal("Experimental", persisted.OtherEnergySourceDescription);
        db.Add(VehicleTechnicalDetails.Create(other.Id, second.Id, new()));
        var ownershipFailure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(cancellation));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(ownershipFailure.InnerException).SqlState);
        db.ChangeTracker.Clear();
        var invalidMeasurements = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE public."VehicleTechnicalDetails" SET "PowerKw" = -1 WHERE "VehicleId" = {vehicle.Id}
            """, cancellation));
        Assert.Equal(PostgresErrorCodes.CheckViolation, invalidMeasurements.SqlState);
        var invalidCategories = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE public."VehicleTechnicalDetails" SET "EnergySources" = ARRAY['Other', 'Other'] WHERE "VehicleId" = {vehicle.Id}
            """, cancellation));
        Assert.Equal(PostgresErrorCodes.CheckViolation, invalidCategories.SqlState);
        await db.Vehicles.Where(row => row.Id == vehicle.Id).ExecuteDeleteAsync(cancellation);
        Assert.Empty(await db.VehicleTechnicalDetails.ToArrayAsync(cancellation));
    }
}
