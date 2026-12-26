using CarTrack.Application.History;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class PhysicalVehicleMigrationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task UpgradeRetainsPersonalIdsVersionsPrecisionAndRecycleGroups()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var connectionString = await postgres.CreateDatabaseAsync(cancellationToken);
        var options = new DbContextOptionsBuilder<CarTrackDbContext>().UseNpgsql(connectionString,
            postgresOptions => postgresOptions.SetPostgresVersion(16, 0).MigrationsHistoryTable("__EFMigrationsHistory", "public")).Options;
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();
        var deleted = Guid.CreateVersion7();
        var drive = Guid.CreateVersion7();
        var archivedDrive = Guid.CreateVersion7();
        var version = Guid.CreateVersion7();
        var deletion = Guid.CreateVersion7();
        // Both hosts run recycle bin cleanup on startup. Keep the archived rows within retention.
        var now = DateTimeOffset.UtcNow;
        await using (var original = new CarTrackDbContext(options))
        {
            await original.GetService<IMigrator>().MigrateAsync("20261218223945_AddVehicleImages", cancellationToken);
            await original.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO public."Users" ("Id", "Issuer", "Subject", "CreatedAt", "LastLoginAt") VALUES
                    ({a}, 'https://example.invalid', 'fixture-a', {now}, {now}),
                    ({b}, 'https://example.invalid', 'fixture-b', {now}, {now});
                INSERT INTO public."Vehicles" ("Id", "UserId", "Version", "ManufacturerName", "ModelName", "Vin", "Notes", "FirstRegistrationYear", "FirstRegistrationMonth", "CreatedAt", "UpdatedAt", "DeletedAt", "DeletionOperationId") VALUES
                    ({first}, {a}, {version}, 'Example', 'Model', 'FIKTIV42', 'fixture-a', 2021, 4, {now}, {now}, NULL, NULL),
                    ({second}, {b}, {version}, 'Example', 'Model', 'FIKTIV42', 'fixture-b', NULL, NULL, {now}, {now}, NULL, NULL),
                    ({deleted}, {a}, {version}, 'Example', 'Archived', NULL, NULL, NULL, NULL, {now}, {now}, {now}, {deletion});
                INSERT INTO public."DrivingEvents" ("Id", "VehicleId", "UserId", "Version", "DateYear", "DateMonth", "ManualDistanceKm", "OverlapConfirmed", "CreatedAt", "UpdatedAt", "DeletedAt", "DeletionOperationId") VALUES
                    ({drive}, {first}, {a}, {version}, 2024, 1, 42, false, {now}, {now}, NULL, NULL),
                    ({archivedDrive}, {deleted}, {a}, {version}, 2024, NULL, 18, false, {now}, {now}, {now}, {deletion});
                """, cancellationToken);
        }
        await using var firstHost = CarTrackTestHost.Create(connectionString);
        await using var secondHost = CarTrackTestHost.Create(connectionString);
        var clients = await Task.WhenAll(Task.Run(firstHost.CreateClient, cancellationToken), Task.Run(secondHost.CreateClient, cancellationToken));
        foreach (var client in clients)
            client.Dispose();
        await using var scope = firstHost.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var vehicles = await db.Vehicles.OrderBy(row => row.Id).ToArrayAsync(cancellationToken);
        Assert.Equal(3, vehicles.Length);
        Assert.Equal(3, await db.PhysicalVehicles.CountAsync(cancellationToken));
        Assert.All(vehicles, row => Assert.Equal(row.Id, row.PhysicalVehicleId));
        Assert.All(vehicles, row => Assert.Equal(version, row.Version));
        Assert.Equal("fixture-a", vehicles.Single(row => row.Id == first).Notes);
        Assert.Equal(4, vehicles.Single(row => row.Id == first).FirstRegistrationMonth);
        Assert.Null(vehicles.Single(row => row.Id == first).FirstRegistrationDay);
        Assert.Equal(deletion, vehicles.Single(row => row.Id == deleted).DeletionOperationId);
        var events = await db.DrivingEvents.ToArrayAsync(cancellationToken);
        Assert.Equal(deletion, events.Single(row => row.Id == archivedDrive).DeletionOperationId);
        Assert.Equal(42m, events.Single(row => row.Id == drive).ManualDistanceKm);
        Assert.Empty(await db.OwnershipPeriods.ToArrayAsync(cancellationToken));
        var lockStore = scope.ServiceProvider.GetRequiredService<IVehicleHistoryLock>();
        Assert.Null(await lockStore.TryLockAsync(a, second, cancellationToken));
        await using var transaction = Assert.IsAssignableFrom<IVehicleHistoryTransaction>(await lockStore.TryLockAsync(a, first, cancellationToken));
        Assert.Equal(first, transaction.Vehicle.Id);
        await transaction.CommitAsync(cancellationToken);
    }
}
