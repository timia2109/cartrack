using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using CarTrack.Application.Images;
using CarTrack.Domain.Images;
using CarTrack.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using CarTrack.Domain.Catalog;
using Microsoft.AspNetCore.Mvc.Testing;
using CarTrack.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace CarTrack.Api.Tests;

public sealed partial class KeycloakAuthenticationTests
{
    [Fact]
    public async Task ProfileArchiveRoundtripUsesNewLocalIdentityAndRollsBackConflictingImports()
    {
        var sourceConnection = await postgres.CreateDatabaseAsync(CancellationToken);
        var targetConnection = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var sourceHost = CreateHost(sourceConnection, new TestClock());
        var interruption = new ImportWriteInterruption();
        await using var targetHost = CreateHost(targetConnection, new TestClock()).WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.AddSingleton<IVehicleImageProcessor, PortableFixtureImageProcessor>();
            services.AddDbContext<CarTrackDbContext>(options => options.AddInterceptors(interruption));
        }));
        using var source = CreateBrowserClient(sourceHost);
        using var target = CreateBrowserClient(targetHost);
        using var foreign = CreateBrowserClient(sourceHost);
        using var sourceLogin = await LoginAsync(source, "basic");
        using var targetLogin = await LoginAsync(target, "administrator");
        using var foreignLogin = await LoginAsync(foreign, "administrator");
        var sourceUser = (await GetMeAsync(source)).GetProperty("id").GetGuid();
        var sourceCsrf = (await source.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        var targetCsrf = (await target.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        async Task<Guid> SeedCatalog(WebApplicationFactory<Program> host)
        {
            await using var scope = host.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            const string provider = "meterapp/vehicle-db";
            var hash = new string('0', 64);
            var make = new CatalogManufacturer { Provider = provider, ExternalId = 9001, Name = "Example", ContentHash = hash };
            var type = new CatalogVehicleType { Provider = provider, ExternalId = 9002, Name = "Passenger Car", ContentHash = hash };
            var model = new CatalogModel { Provider = provider, ExternalMakeId = make.ExternalId, ExternalVehicleTypeId = type.ExternalId,
                ExternalModelId = 9003, ManufacturerId = make.Id, VehicleTypeId = type.Id, Name = "Touring", MakeName = make.Name,
                FirstYear = 2020, LastYear = 2020, YearCount = 1, ContentHash = hash };
            db.AddRange(make, type, model);
            await db.SaveChangesAsync(CancellationToken);
            return model.Id;
        }
        var sourceModelId = await SeedCatalog(sourceHost);
        using var created = await WriteVehicleAsync(source, HttpMethod.Post, "/api/v1/vehicles", new { manufacturerName = "Example", modelName = "Touring", catalogModelId = sourceModelId, vin = "TEST0000000000001", buildYear = 2020, notes = "Private note", nickname = "Private nickname" }, sourceCsrf);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var original = await created.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var id = original.GetProperty("id").GetGuid();
        var route = $"/api/v1/vehicles/{id}";
        using (var details = await WriteVehicleAsync(source, HttpMethod.Post, route + "/technical-details", new { powerKw = 123m }, sourceCsrf))
            Assert.Equal(HttpStatusCode.Created, details.StatusCode);
        using (var assigned = await WriteVehicleAsync(source, HttpMethod.Post, route + "/plate-assignments", new { plate = new { countryCode = "DE", displayValue = "ZZ-CT 999" }, validFrom = new { year = 2020 }, isPrimary = true }, sourceCsrf))
            Assert.Equal(HttpStatusCode.Created, assigned.StatusCode);
        var imageBytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "VehicleImages", "portable.webp"), CancellationToken);
        var content = PublicVehicleImageContent.Create(imageBytes, imageBytes, 320, 240);
        var publicImage = VehicleImage.CreateWikimedia(sourceUser, id, content,
            new WikimediaAttribution("Fixture", "https://commons.wikimedia.org/wiki/File:CarTrack-fixture.webp", "Fictional artist", "CC BY 4.0",
                "https://creativecommons.org/licenses/by/4.0/", null, "Converted to WebP."), DateTimeOffset.UtcNow);
        publicImage.SetPrimary(true);
        await using (var scope = sourceHost.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            db.AddRange(content, publicImage, VehicleImage.CreateUpload(sourceUser, id, imageBytes, imageBytes, 320, 240, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync(CancellationToken);
        }
        using (var denied = await foreign.GetAsync(route + "/profile-export", CancellationToken))
            Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);

        async Task<byte[]> Export(string parameters)
        {
            using var response = await source.GetAsync(route + "/profile-export" + parameters, CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/zip", response.Content.Headers.ContentType?.MediaType);
            return await response.Content.ReadAsByteArrayAsync(CancellationToken);
        }
        async Task InspectManifest(byte[] bytes, bool includedVin, bool includedPlates)
        {
            using var archive = new ZipArchive(new MemoryStream(bytes));
            using var manifest = archive.GetEntry("profile.json")!.Open();
            using var document = await JsonDocument.ParseAsync(manifest, cancellationToken: CancellationToken);
            Assert.Equal(includedVin ? JsonValueKind.String : JsonValueKind.Null, document.RootElement.GetProperty("vehicle").GetProperty("vin").ValueKind);
            Assert.Equal(includedPlates ? 1 : 0, document.RootElement.GetProperty("plates").GetArrayLength());
            Assert.DoesNotContain("Private note", document.RootElement.GetRawText());
            Assert.DoesNotContain("Private nickname", document.RootElement.GetRawText());
            Assert.DoesNotContain(sourceModelId.ToString(), document.RootElement.GetRawText());
            Assert.Equal(9003, document.RootElement.GetProperty("catalog").GetProperty("modelId").GetInt64());
        }
        var omitted = await Export("");
        await InspectManifest(omitted, false, false);
        await InspectManifest(await Export("?includeVin=true"), true, false);
        await InspectManifest(await Export("?includePlates=true"), false, true);
        var exported = await Export("?includeVin=true&includePlates=true");
        async Task<HttpResponseMessage> Import(byte[] data, CancellationToken? requestToken = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/vehicles/profile-import") { Content = new ByteArrayContent(data) };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
            request.Headers.Add("X-CSRF-TOKEN", targetCsrf);
            return await target.SendAsync(request, requestToken ?? CancellationToken);
        }
        await InspectManifest(exported, true, true);
        using (var fallback = await Import(omitted))
        {
            Assert.Equal(HttpStatusCode.Created, fallback.StatusCode);
            var fallbackId = (await fallback.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
            var fallbackProfile = await target.GetFromJsonAsync<JsonElement>($"/api/v1/vehicles/{fallbackId}", CancellationToken);
            Assert.Equal(JsonValueKind.Null, fallbackProfile.GetProperty("catalogModelId").ValueKind);
            Assert.Equal("Touring", fallbackProfile.GetProperty("modelName").GetString());
        }
        var targetModelId = await SeedCatalog(targetHost);
        Assert.NotEqual(sourceModelId, targetModelId);
        async Task<int[]> CountsAsync()
        {
            await using var scope = targetHost.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            return [await db.Vehicles.CountAsync(CancellationToken), await db.PhysicalVehicles.CountAsync(CancellationToken),
                await db.VehicleTechnicalDetails.CountAsync(CancellationToken), await db.PlateAssignments.CountAsync(CancellationToken),
                await db.VehicleImages.CountAsync(CancellationToken), await db.PublicVehicleImageContents.CountAsync(CancellationToken)];
        }
        var beforeCancellation = await CountsAsync();
        using (var cancellation = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken))
        {
            interruption.Arm();
            var pendingImport = Import(exported, cancellation.Token);
            try
            {
                // The interceptor runs after an actual PostgreSQL write and only inside the import transaction.
                await interruption.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15), CancellationToken);
            }
            finally { await cancellation.CancelAsync(); }
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pendingImport);
            await interruption.Interrupted.Task.WaitAsync(TimeSpan.FromSeconds(15), CancellationToken);
        }
        Assert.Equal(beforeCancellation, await CountsAsync());
        var attempts = await Task.WhenAll(Import(exported), Import(exported));
        using var imported = Assert.Single(attempts, response => response.StatusCode == HttpStatusCode.Created);
        using var rejectedConcurrentImport = Assert.Single(attempts, response => response.StatusCode == HttpStatusCode.Conflict);
        var importedId = (await imported.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
        Assert.NotEqual(id, importedId);
        var targetRoute = $"/api/v1/vehicles/{importedId}";
        var targetVehicle = await target.GetFromJsonAsync<JsonElement>(targetRoute, CancellationToken);
        Assert.Equal(original.GetProperty("vin").GetString(), targetVehicle.GetProperty("vin").GetString());
        Assert.Equal(JsonValueKind.Null, targetVehicle.GetProperty("notes").ValueKind);
        Assert.Equal(targetModelId, targetVehicle.GetProperty("catalogModelId").GetGuid());
        var technical = await target.GetFromJsonAsync<JsonElement>(targetRoute + "/technical-details", CancellationToken);
        Assert.Equal(123m, technical.GetProperty("profile").GetProperty("powerKw").GetDecimal());
        var assignments = await target.GetFromJsonAsync<JsonElement>(targetRoute + "/plate-assignments", CancellationToken);
        Assert.Equal("ZZ-CT 999", assignments[0].GetProperty("plate").GetProperty("displayValue").GetString());
        var gallery = await target.GetFromJsonAsync<JsonElement>(targetRoute + "/images", CancellationToken);
        var mainImageId = gallery.GetProperty("mainImageId").GetGuid();
        var images = gallery.GetProperty("images");
        Assert.Equal(2, images.GetArrayLength());
        var mainImage = Assert.Single(images.EnumerateArray(), image => image.GetProperty("id").GetGuid() == mainImageId);
        Assert.Equal("CC BY 4.0", mainImage.GetProperty("licenseName").GetString());
        Assert.Equal("Fictional artist", mainImage.GetProperty("author").GetString());
        foreach (var image in images.EnumerateArray())
        {
            var imageRoute = $"{targetRoute}/images/{image.GetProperty("id").GetGuid()}/content";
            Assert.Equal(imageBytes, await target.GetByteArrayAsync(imageRoute, CancellationToken));
            Assert.Equal(imageBytes, await target.GetByteArrayAsync(imageRoute + "?thumbnail=true", CancellationToken));
        }
        using (var duplicate = await Import(exported)) Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        // A plate-only conflict occurs after the vehicle and its technical data have been saved
        // within the transaction. It must roll both writes back, even without a duplicate VIN.
        using (var plateConflict = await Import(await Export("?includePlates=true")))
            Assert.Equal(HttpStatusCode.Conflict, plateConflict.StatusCode);
        using (var malformed = await Import([1, 2, 3])) Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        var checksumMismatch = exported.ToArray();
        var centralDirectoryOffset = BinaryPrimitives.ReadInt32LittleEndian(checksumMismatch.AsSpan(checksumMismatch.Length - 6, 4));
        Assert.Equal(0x02014b50, BinaryPrimitives.ReadInt32LittleEndian(checksumMismatch.AsSpan(centralDirectoryOffset, 4)));
        checksumMismatch[centralDirectoryOffset + 16] ^= 1;
        using (var invalidChecksum = await Import(checksumMismatch))
            Assert.Equal(HttpStatusCode.BadRequest, invalidChecksum.StatusCode);
        byte[] InvalidArchive(string entryPath, int bytes)
        {
            using var buffer = new MemoryStream();
            using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
            {
                using var entry = zip.CreateEntry(entryPath, CompressionLevel.Fastest).Open();
                var chunk = new byte[64 * 1024];
                for (var remaining = bytes; remaining > 0; remaining -= chunk.Length)
                    entry.Write(chunk.AsSpan(0, Math.Min(remaining, chunk.Length)));
            }
            return buffer.ToArray();
        }
        using (var traversal = await Import(InvalidArchive("../profile.json", 4))) Assert.Equal(HttpStatusCode.BadRequest, traversal.StatusCode);
        using (var oversized = await Import(InvalidArchive("profile.json", 100_000_001))) Assert.Equal(HttpStatusCode.RequestEntityTooLarge, oversized.StatusCode);
        var vehicles = await target.GetFromJsonAsync<JsonElement>("/api/v1/vehicles", CancellationToken);
        Assert.Equal(2, vehicles.GetProperty("total").GetInt64());
    }

    private sealed class ImportWriteInterruption : SaveChangesInterceptor
    {
        private int armed;
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Interrupted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void Arm() => Interlocked.Exchange(ref armed, 1);

        public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            var db = eventData.Context;
            if (db?.Database.CurrentTransaction is not null && db.ChangeTracker.Entries<VehicleTechnicalDetails>().Any() &&
                Interlocked.Exchange(ref armed, 0) == 1)
            {
                Entered.SetResult();
                try { await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken); }
                finally { Interrupted.SetResult(); }
            }
            return result;
        }
    }

    // The host-level API test uses a fictional WebP fixture, exercising format checks, both
    // rendition files and persistence. The native decoder is independently tested in the runtime image.
    private sealed class PortableFixtureImageProcessor : IVehicleImageProcessor
    {
        public Task<ProcessedVehicleImage> ProcessAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken) =>
            Task.FromResult(new ProcessedVehicleImage(data.ToArray(), data.ToArray(), 320, 240));
    }
}
