using CarTrack.Domain.Catalog;
using CarTrack.Domain.History;
using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class VehiclePersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
    private static readonly VehicleProfile Profile = new() { ManufacturerName = "Fiktiver Hersteller", ModelName = "Fiktives Modell" };

    [Fact]
    public async Task PersistsDatePrecisionAndRejectsDuplicateActiveVinWithinOneOwner()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var firstOwner = User("fixture-a");
        var secondOwner = User("fixture-b");
        var profile = Profile with { Vin = " fiktiv 42 ", FirstRegistration = new HistoricalDate(2020, 6), BuildYear = 2020 };
        var first = Vehicle.Create(firstOwner.Id, profile, Now, confirmHistoricalVin: true);
        var other = Vehicle.Create(secondOwner.Id, profile, Now, confirmHistoricalVin: true);
        db.AddRange(firstOwner, secondOwner, first, other);
        await db.SaveChangesAsync(CancellationToken);
        var firstId = first.Id;
        db.ChangeTracker.Clear();
        var restored = await db.Vehicles.SingleAsync(vehicle => vehicle.Id == firstId, CancellationToken);
        Assert.Equal(new HistoricalDate(2020, 6), restored.FirstRegistration);
        Assert.Null(restored.FirstRegistrationDay);
        Assert.Equal("FIKTIV42", restored.Vin);
        Assert.Equal(firstOwner.Id, restored.UserId);

        var duplicate = Vehicle.Create(firstOwner.Id, profile, Now, confirmHistoricalVin: true);
        db.Add(duplicate);
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
        db.Entry(duplicate).State = EntityState.Detached;
        restored.Delete(Guid.CreateVersion7(), Now.AddDays(1));
        await db.SaveChangesAsync(CancellationToken);
        db.Add(duplicate);
        await db.SaveChangesAsync(CancellationToken);
        restored.Restore(Now.AddDays(2));
        failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
        db.ChangeTracker.Clear();
        Assert.NotNull((await db.Vehicles.SingleAsync(vehicle => vehicle.Id == firstId, CancellationToken)).DeletedAt);
        Assert.Equal(2, await db.Vehicles.CountAsync(vehicle => vehicle.DeletedAt == null, CancellationToken));
    }

    [Fact]
    public async Task DatabaseEnforcesCalendarComponentsAndOptimisticConcurrency()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var firstScope = host.Services.CreateAsyncScope();
        await using var secondScope = host.Services.CreateAsyncScope();
        var firstDb = firstScope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var secondDb = secondScope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var owner = User("fixture");
        var vehicle = Vehicle.Create(owner.Id, Profile with { FirstRegistration = new HistoricalDate(2024, 2, 29) }, Now);
        firstDb.AddRange(owner, vehicle);
        await firstDb.SaveChangesAsync(CancellationToken);
        var concurrent = await secondDb.Vehicles.SingleAsync(row => row.Id == vehicle.Id, CancellationToken);
        vehicle.ChangeProfile(vehicle.GetProfile() with { Color = "Blau" }, Now.AddMinutes(1));
        concurrent.ChangeProfile(concurrent.GetProfile() with { Color = "Rot" }, Now.AddMinutes(1));
        await firstDb.SaveChangesAsync(CancellationToken);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondDb.SaveChangesAsync(CancellationToken));
        var persisted = await firstDb.Vehicles.AsNoTracking().SingleAsync(row => row.Id == vehicle.Id, CancellationToken);
        Assert.Equal("Blau", persisted.Color);
        Assert.Equal(new HistoricalDate(2024, 2, 29), persisted.FirstRegistration);
        var invalidDate = await Assert.ThrowsAsync<PostgresException>(() => firstDb.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE public."Vehicles" SET "FirstRegistrationDay" = 30 WHERE "Id" = {vehicle.Id}
            """, CancellationToken));
        Assert.Equal(PostgresErrorCodes.CheckViolation, invalidDate.SqlState);
    }

    [Fact]
    public async Task CatalogModelYearCannotReferenceAnotherModel()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var owner = User("fixture");
        const string provider = "fixture-provider";
        var hash = new string('0', 64);
        var make = new CatalogManufacturer { Provider = provider, ExternalId = 1, Name = "Fiktiver Hersteller", ContentHash = hash };
        var type = new CatalogVehicleType { Provider = provider, ExternalId = 2, Name = "Fiktiver Typ", ContentHash = hash };
        CatalogModel MakeModel(long id) => new()
        {
            Provider = provider, ExternalModelId = id, ExternalMakeId = make.ExternalId, ExternalVehicleTypeId = type.ExternalId,
            ManufacturerId = make.Id, VehicleTypeId = type.Id, MakeName = make.Name, Name = $"Fiktives Modell {id}",
            FirstYear = 2020, LastYear = 2020, YearCount = 1, ContentHash = hash,
        };
        var first = MakeModel(3);
        var second = MakeModel(4);
        var year = new CatalogModelYear
        {
            Provider = provider, ExternalModelId = first.ExternalModelId, ExternalMakeId = make.ExternalId, ExternalVehicleTypeId = type.ExternalId,
            ModelId = first.Id, Year = 2020, ContentHash = hash,
        };
        db.AddRange(owner, make, type, first, second, year);
        await db.SaveChangesAsync(CancellationToken);
        db.Add(Vehicle.Create(owner.Id, Profile with { CatalogModelId = second.Id, CatalogModelYearId = year.Id }, Now));
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
    }

    private static CarTrackUser User(string subject) => CarTrackUser.Create("https://example.invalid/fixture", subject, null, Now);
}
