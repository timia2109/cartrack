using CarTrack.Application.History;
using CarTrack.Domain.History;
using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class VehicleOdometerTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task ReadingsAreAppendOnlyIdempotentAndScopedToThePersonalVehicle()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = CarTrackTestHost.Create(await postgres.CreateDatabaseAsync(cancellationToken));
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var now = new DateTimeOffset(2024, 5, 2, 12, 0, 0, TimeSpan.Zero);
        var owner = CarTrackUser.Create("https://example.invalid", "fixture-a", null, now);
        var foreign = CarTrackUser.Create("https://example.invalid", "fixture-b", null, now);
        var vehicle = Vehicle.Create(owner.Id, new VehicleProfile { ManufacturerName = "Example", ModelName = "Fixture" }, now);
        var period = OwnershipPeriod.Create(owner.Id, vehicle.Id, new OwnershipProfile { From = new HistoricalDate(2023, 5) }, now);
        var legacy = OdometerReading.Create(owner.Id, period.Id, new OdometerReadingProfile(12000, OdometerReadingKind.Takeover, new HistoricalDate(2023, 5)), now);
        db.AddRange(owner, foreign, vehicle, period, legacy);
        await db.SaveChangesAsync(cancellationToken);
        var service = scope.ServiceProvider.GetRequiredService<VehicleOdometerService>();
        Assert.Equal(12000m, (await service.ReadAsync(owner.Id, vehicle.Id, cancellationToken))?.Kilometers);
        Assert.Null(await service.ReadAsync(foreign.Id, vehicle.Id, cancellationToken));
        var request = new VehicleOdometerInput(Guid.CreateVersion7(), 14500, now);
        async Task<VehicleOdometerOverview?> AppendAsync()
        {
            await using var another = host.Services.CreateAsyncScope();
            return await another.ServiceProvider.GetRequiredService<VehicleOdometerService>().WriteAsync(owner.Id, vehicle.Id, request, cancellationToken);
        }
        var parallel = await Task.WhenAll(AppendAsync(), AppendAsync());
        Assert.All(parallel, row => Assert.Equal(14500m, row?.Kilometers));
        Assert.Equal(1, await db.VehicleOdometerMeasurements.CountAsync(cancellationToken));
        Assert.Null(await service.WriteAsync(foreign.Id, vehicle.Id, request, cancellationToken));
        var conflict = await Assert.ThrowsAsync<HistoryValidationException>(() => service.WriteAsync(owner.Id, vehicle.Id,
            request with { Kilometers = 15000 }, cancellationToken));
        Assert.Equal("odometer_request_conflict", conflict.Code);
        var reverse = await service.WriteAsync(owner.Id, vehicle.Id, new VehicleOdometerInput(Guid.CreateVersion7(), 14000, now.AddHours(1)), cancellationToken);
        Assert.Equal(14000m, reverse?.Kilometers);
        Assert.Contains("reversed_odometer_readings", reverse!.Warnings);
        var another = await service.WriteAsync(owner.Id, vehicle.Id, new VehicleOdometerInput(Guid.CreateVersion7(), 15000, now.AddHours(1)), cancellationToken);
        Assert.True(another?.Ambiguous);
        Assert.Null(another?.Kilometers);
        Assert.Equal(4, another?.Readings.Count);
        Assert.Single(await db.OdometerReadings.ToArrayAsync(cancellationToken));
    }
}
