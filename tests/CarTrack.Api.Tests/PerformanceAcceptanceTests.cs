using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Net.Http.Json;
using CarTrack.Application.Catalog;
using CarTrack.Domain.History;
using CarTrack.Domain.Plates;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence;
using CarTrack.VehicleCatalog.Providers.MeterApp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using CarTrack.IntegrationTests;

namespace CarTrack.Api.Tests;

public sealed partial class KeycloakAuthenticationTests
{
    public static bool HasPerformanceReference => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CARTRACK_TEST_METERAPP_SNAPSHOT"));

    [Fact(Skip = "A verified MeterApp snapshot is needed for the performance acceptance measurement.",
        SkipUnless = nameof(HasPerformanceReference))]
    public async Task MeasurePersonalAndCatalogRequestLatencyOnRealPostgres()
    {
        const int vehicleCount = 300;
        const int eventsPerVehicle = 20;
        const int ownedCount = 120;
        const int samples = 60;
        const int parallelism = 4;
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        await using var host = CreateHost(connectionString, clock);
        using var client = CreateBrowserClient(host);
        using var login = await LoginAsync(client, "basic");
        Assert.Equal(HttpStatusCode.Redirect, login.Callback.StatusCode);
        var userId = (await GetMeAsync(client)).GetProperty("id").GetGuid();
        var csrf = (await client.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();

        var directory = Environment.GetEnvironmentVariable("CARTRACK_TEST_METERAPP_SNAPSHOT")!;
        await using var manifestFile = File.OpenRead(Path.Combine(directory, "datapackage.json"));
        var manifest = await MeterAppManifest.ReadAsync(manifestFile, CancellationToken);
        await using var archiveFile = File.OpenRead(Path.Combine(directory, "vehicle-db.csv.tar.gz"));
        using var archive = await MeterAppArchive.ExtractAsync(archiveFile, manifest, 2_000_000_000, CancellationToken);
        var snapshot = MeterAppSnapshotReader.ReadGraph(archive, CancellationToken);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
            Assert.True(await lease.TryAcquireAsync(CancellationToken));
            Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
            await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken);
            await scope.ServiceProvider.GetRequiredService<ICatalogStaging>().StageAsync(snapshot, CancellationToken);
            await scope.ServiceProvider.GetRequiredService<ICatalogDelta>().ApplyAsync("meterapp/vehicle-db", 10, CancellationToken);
            await transaction.CommitAsync(CancellationToken);
        }

        Guid[] vehicleIds;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            var now = clock.GetUtcNow();
            var vehicles = Enumerable.Range(0, vehicleCount).Select(index => Vehicle.Create(userId, new VehicleProfile
            {
                ManufacturerName = $"Benchmark Make {index % 12}",
                ModelName = $"Benchmark Model {index}",
                BuildYear = 2000 + index % 20,
            }, now)).ToArray();
            vehicleIds = vehicles.Select(vehicle => vehicle.Id).ToArray();
            db.Vehicles.AddRange(vehicles);
            foreach (var vehicle in vehicles)
                for (var eventIndex = 0; eventIndex < eventsPerVehicle; eventIndex++)
                    db.DrivingEvents.Add(DrivingEvent.Create(userId, vehicle.Id, new DrivingEventProfile
                    {
                        Date = new HistoricalDate(2022 + eventIndex % 3, 1 + eventIndex % 12, 1 + eventIndex),
                        ManualDistanceKm = 30 + eventIndex,
                        UsageType = DrivingUsageType.OwnVehicle,
                    }, now));
            for (var index = 0; index < ownedCount; index++)
            {
                var vehicle = vehicles[index];
                var period = OwnershipPeriod.Create(userId, vehicle.Id, new OwnershipProfile
                {
                    From = new HistoricalDate(2022, 1, 1), Status = OwnershipStatus.Current, Type = OwnershipType.Ownership,
                }, now);
                db.OwnershipPeriods.Add(period);
                db.OdometerReadings.AddRange(
                    OdometerReading.Create(userId, period.Id, new OdometerReadingProfile(20_000, OdometerReadingKind.Takeover, new HistoricalDate(2022, 1, 1)), now),
                    OdometerReading.Create(userId, period.Id, new OdometerReadingProfile(50_000, OdometerReadingKind.Intermediate, new HistoricalDate(2024, 1, 1)), now));
                var plate = LicensePlate.Create(userId, PlateNumber.FromInput("DE", $"ZZ-FX {index + 1000}"));
                db.AddRange(plate, PlateAssignment.Create(userId, vehicle.Id, plate.Id,
                    new PlateAssignmentProfile { ValidFrom = new HistoricalDate(2022, 1, 1), IsPrimary = true }, now));
            }
            await db.SaveChangesAsync(CancellationToken);
            await db.Database.ExecuteSqlRawAsync("ANALYZE", CancellationToken);
        }

        async Task MeasureAsync(string label, HttpStatusCode expected, Func<int, Task<HttpResponseMessage>> request)
        {
            async Task<double> SampleAsync(int index)
            {
                var started = Stopwatch.GetTimestamp();
                using var response = await request(index);
                Assert.Equal(expected, response.StatusCode);
                _ = await response.Content.ReadAsByteArrayAsync(CancellationToken);
                return Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            }
            for (var index = 0; index < 8; index++)
                await SampleAsync(index);
            var results = new List<double>(samples);
            for (var index = 0; index < samples; index += parallelism)
                results.AddRange(await Task.WhenAll(Enumerable.Range(index, parallelism).Select(SampleAsync)));
            results.Sort();
            var p50 = results[(int)Math.Ceiling(samples * .50) - 1];
            var p95 = results[(int)Math.Ceiling(samples * .95) - 1];
            TestContext.Current.TestOutputHelper!.WriteLine($"{label}: p50={p50:F1} ms, p95={p95:F1} ms, max={results[^1]:F1} ms");
        }

        TestContext.Current.TestOutputHelper!.WriteLine($"Reference {manifest.Version}, {manifest.Resources["models"].RowCount} catalog models, " +
            $"{vehicleCount} private vehicles, {vehicleCount * eventsPerVehicle} drives, {ownedCount} ownership periods, " +
            $"{ownedCount * 2} readings, {ownedCount} plates; {samples} requests, {parallelism} concurrent, 8 warmups per operation.");
        await MeasureAsync("Catalog search", HttpStatusCode.OK, _ => client.GetAsync("/api/v1/catalog/search?q=audi%20a4", CancellationToken));
        await MeasureAsync("Private and catalog search", HttpStatusCode.OK, _ => WriteVehicleAsync(client, HttpMethod.Post, "/api/v1/search",
            new { text = "Benchmark Model" }, csrf));
        await MeasureAsync("Garage", HttpStatusCode.OK, _ => client.GetAsync("/api/v1/garage?current=true", CancellationToken));
        await MeasureAsync("Statistics", HttpStatusCode.OK, _ => client.GetAsync("/api/v1/statistics", CancellationToken));
        await MeasureAsync("Save drive", HttpStatusCode.Created, index => WriteVehicleAsync(client, HttpMethod.Post,
            $"/api/v1/vehicles/{vehicleIds[index % vehicleCount]}/driving-events", new { manualDistanceKm = 12 }, csrf));
    }
}
