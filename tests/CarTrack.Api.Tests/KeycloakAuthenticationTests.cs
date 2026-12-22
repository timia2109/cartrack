using System.Net;
using System.Buffers.Binary;
using System.IO.Compression;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using CarTrack.Domain.Catalog;
using CarTrack.Domain.History;
using CarTrack.Domain.Images;
using CarTrack.Domain.Vehicles;
using CarTrack.Application.Images;
using CarTrack.VehicleImages;
using CarTrack.Infrastructure.Persistence;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Images;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Npgsql;
using Xunit;
using CarTrack.IntegrationTests;

namespace CarTrack.Api.Tests;

[Collection("MeterApp temporary files")]
public sealed partial class KeycloakAuthenticationTests(PostgresFixture postgres, KeycloakFixture keycloak)
    : IClassFixture<PostgresFixture>, IClassFixture<KeycloakFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private static Uri PublicOrigin => new(KeycloakFixture.PublicUrl);

    public static bool HasBuiltCarTrackImage => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CARTRACK_TEST_APP_IMAGE"));

    [Fact]
    public async Task RestoredBackupRetainsTheUserAndKeyRingButInvalidatedSessionsRequireNewLogin()
    {
        var sourceConnectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var destinationConnectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        await using var sourceHost = CreateHost(sourceConnectionString, clock);
        using var sourceClient = CreateBrowserClient(sourceHost);
        using var login = await LoginAsync(sourceClient, "basic");
        Assert.Equal(HttpStatusCode.Redirect, login.Callback.StatusCode);
        var identity = (await GetMeAsync(sourceClient)).GetProperty("id").GetGuid();
        var csrf = (await sourceClient.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        using (var language = await SetLanguageAsync(sourceClient, "de", csrf))
            Assert.Equal(HttpStatusCode.NoContent, language.StatusCode);
        var cookie = SessionCookie(login.Callback).Split(';')[0];

        var fixtureBytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "VehicleImages", "fixture.webp"), CancellationToken);
        var now = clock.GetUtcNow();
        var hash = new string('0', 64);
        const string catalogProvider = "meterapp/vehicle-db";
        var make = new CatalogManufacturer { Provider = catalogProvider, ExternalId = 1, Name = "Backup fixture make", ContentHash = hash };
        var type = new CatalogVehicleType { Provider = catalogProvider, ExternalId = 2, Name = "Passenger Car", ContentHash = hash };
        var model = new CatalogModel { Provider = catalogProvider, ExternalModelId = 3, ExternalVehicleTypeId = 2, ExternalMakeId = 1,
            ManufacturerId = make.Id, VehicleTypeId = type.Id, Name = "Backup fixture model", MakeName = make.Name,
            FirstYear = 2020, LastYear = 2020, YearCount = 1, ContentHash = hash };
        var vehicle = Vehicle.Create(identity, new VehicleProfile { ManufacturerName = make.Name, ModelName = model.Name,
            CatalogModelId = model.Id, VehicleType = type.Name }, now);
        var drive = DrivingEvent.Create(identity, vehicle.Id, new DrivingEventProfile { Date = new HistoricalDate(2023, 5, 1),
            ManualDistanceKm = 12 }, now);
        var owned = OwnershipPeriod.Create(identity, vehicle.Id, new OwnershipProfile
        {
            From = new HistoricalDate(2022, 1, 1), Status = OwnershipStatus.Current, Type = OwnershipType.Ownership,
        }, now);
        var reading = OdometerReading.Create(identity, owned.Id,
            new OdometerReadingProfile(20_000, OdometerReadingKind.Takeover, new HistoricalDate(2022, 1, 1)), now);
        var ownImage = VehicleImage.CreateUpload(identity, vehicle.Id, fixtureBytes, fixtureBytes, 1200, 600, now);
        var publicContent = PublicVehicleImageContent.Create(fixtureBytes, fixtureBytes, 1200, 600);
        var attributed = VehicleImage.CreateWikimedia(identity, vehicle.Id, publicContent,
            new WikimediaAttribution("Fixture", "https://commons.wikimedia.org/wiki/File:CarTrack-fixture.webp", "Fictional artist",
                "CC BY 4.0", "https://creativecommons.org/licenses/by/4.0/", null, "Converted to WebP."), now);
        await using (var seed = sourceHost.Services.CreateAsyncScope())
        {
            var db = seed.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            db.AddRange(make, type, model, vehicle, drive, owned, reading, ownImage, publicContent, attributed);
            await db.SaveChangesAsync(CancellationToken);
        }

        await postgres.BackupAndRestoreAsync(sourceConnectionString, destinationConnectionString, CancellationToken);

        // The restored key ring and sessions are both present in the archive. As part of the restore
        // procedure, invalidate the sessions before exposing the restored application.
        await using (var restoredConnection = new NpgsqlConnection(destinationConnectionString))
        {
            await restoredConnection.OpenAsync(CancellationToken);
            await using var keys = new NpgsqlCommand("SELECT count(*) FROM public.\"DataProtectionKeys\"", restoredConnection);
            Assert.True(Assert.IsType<long>(await keys.ExecuteScalarAsync(CancellationToken)) > 0);
            await using var sessions = new NpgsqlCommand("DELETE FROM public.\"UserSessions\"", restoredConnection);
            Assert.Equal(1, await sessions.ExecuteNonQueryAsync(CancellationToken));
        }

        await using var restoredHost = CreateHost(destinationConnectionString, clock);
        using var oldCookieClient = restoredHost.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = PublicOrigin,
            AllowAutoRedirect = false,
            HandleCookies = false,
        });
        oldCookieClient.DefaultRequestHeaders.Add("Cookie", cookie);
        using var invalidated = await oldCookieClient.GetAsync("/api/v1/me", CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, invalidated.StatusCode);

        using var freshClient = CreateBrowserClient(restoredHost);
        using var freshLogin = await LoginAsync(freshClient, "basic");
        Assert.Equal(HttpStatusCode.Redirect, freshLogin.Callback.StatusCode);
        var restoredUser = await GetMeAsync(freshClient);
        Assert.Equal(identity, restoredUser.GetProperty("id").GetGuid());
        Assert.Equal("de", restoredUser.GetProperty("language").GetString());
        var route = $"/api/v1/vehicles/{vehicle.Id}";
        var restoredVehicle = await freshClient.GetFromJsonAsync<JsonElement>(route, CancellationToken);
        Assert.Equal(model.Id, restoredVehicle.GetProperty("catalogModelId").GetGuid());
        var history = await freshClient.GetFromJsonAsync<JsonElement>(route + "/driving-events", CancellationToken);
        Assert.Equal(12, history.GetProperty("events")[0].GetProperty("distanceKm").GetDecimal());
        var catalog = await freshClient.GetFromJsonAsync<JsonElement>("/api/v1/catalog/search?q=Backup%20fixture%20model", CancellationToken);
        Assert.Equal(model.Id, Assert.Single(catalog.GetProperty("models").EnumerateArray()).GetProperty("id").GetGuid());
        var gallery = await freshClient.GetFromJsonAsync<JsonElement>(route + "/images", CancellationToken);
        Assert.Equal(2, gallery.GetProperty("images").GetArrayLength());
        Assert.Equal(ownImage.Id, gallery.GetProperty("mainImageId").GetGuid());
        Assert.Contains(gallery.GetProperty("images").EnumerateArray(), image => image.GetProperty("licenseName").GetString() == "CC BY 4.0");
        foreach (var imageId in new[] { ownImage.Id, attributed.Id })
        {
            using var restoredImage = await freshClient.GetAsync($"{route}/images/{imageId}/content", CancellationToken);
            Assert.Equal(HttpStatusCode.OK, restoredImage.StatusCode);
            Assert.Equal(fixtureBytes, await restoredImage.Content.ReadAsByteArrayAsync(CancellationToken));
        }

        // The original isolated database was not changed by the restore.
        var originalUser = await GetMeAsync(sourceClient);
        Assert.Equal(identity, originalUser.GetProperty("id").GetGuid());
        Assert.Equal("de", originalUser.GetProperty("language").GetString());
    }

    [Fact(Skip = "Build the local application image and set CARTRACK_TEST_APP_IMAGE to run the container-switch test.",
        SkipUnless = nameof(HasBuiltCarTrackImage))]
    public async Task ValidRealLoginCookieRemainsUsableAfterReplacingAnActualApplicationContainer()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var loginHost = CreateHost(connectionString, new TestClock(), developmentHttp: true);
        using var loginClient = CreateBrowserClient(loginHost, new Uri(KeycloakFixture.DevelopmentPublicUrl));
        using var login = await LoginAsync(loginClient, "administrator");
        Assert.Equal(HttpStatusCode.Redirect, login.Callback.StatusCode);
        var identity = (await GetMeAsync(loginClient)).GetProperty("id").GetGuid();
        var cookie = login.Callback.Headers.GetValues("Set-Cookie").Single(value =>
            value.StartsWith("CarTrack.Dev.Session=", StringComparison.Ordinal)).Split(';')[0];

        var image = Environment.GetEnvironmentVariable("CARTRACK_TEST_APP_IMAGE")!;
        var containerConnectionString = PostgresFixture.GetContainerConnectionString(connectionString);

        // The freshly validated session needs no IdP connection until its revalidation interval expires.
        // Both actual containers share only the isolated PostgreSQL database and its key ring.
        await using (var first = CreateApplicationContainer(image, containerConnectionString))
        {
            await first.StartAsync(CancellationToken);
            using var client = CreateContainerClient(first, cookie);
            Assert.Equal(identity, (await GetMeAsync(client)).GetProperty("id").GetGuid());
            await AssertContainerBuildStatusAsync(client);
        }

        await using var replacement = CreateApplicationContainer(image, containerConnectionString);
        await replacement.StartAsync(CancellationToken);
        using var replacementClient = CreateContainerClient(replacement, cookie);
        Assert.Equal(identity, (await GetMeAsync(replacementClient)).GetProperty("id").GetGuid());
        await AssertContainerBuildStatusAsync(replacementClient);
    }

    [Fact(Skip = "Build the local application image and set CARTRACK_TEST_APP_IMAGE to test native image processing.",
        SkipUnless = nameof(HasBuiltCarTrackImage))]
    public async Task ActualContainerProcessesPrivateImagesAndEnforcesOwnershipAndVersions()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var loginHost = CreateHost(connectionString, new TestClock(), developmentHttp: true);
        using var ownerBrowser = CreateBrowserClient(loginHost, new Uri(KeycloakFixture.DevelopmentPublicUrl));
        using var otherBrowser = CreateBrowserClient(loginHost, new Uri(KeycloakFixture.DevelopmentPublicUrl));
        using var ownerLogin = await LoginAsync(ownerBrowser, "basic");
        using var otherLogin = await LoginAsync(otherBrowser, "administrator");
        Assert.Equal(HttpStatusCode.Redirect, ownerLogin.Callback.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, otherLogin.Callback.StatusCode);
        await using var container = CreateApplicationContainer(Environment.GetEnvironmentVariable("CARTRACK_TEST_APP_IMAGE")!,
            PostgresFixture.GetContainerConnectionString(connectionString));
        await container.StartAsync(CancellationToken);
        // Development HTTP uses a separate cookie name from production.
        static string DevelopmentCookie(HttpResponseMessage callback) => callback.Headers.GetValues("Set-Cookie")
            .Single(value => value.StartsWith("CarTrack.Dev.Session=", StringComparison.Ordinal)).Split(';')[0];
        using var owner = CreateContainerClient(container, DevelopmentCookie(ownerLogin.Callback));
        using var other = CreateContainerClient(container, DevelopmentCookie(otherLogin.Callback));
        async Task<string> AddCsrfAsync(HttpClient client)
        {
            using var csrfResponse = await client.GetAsync("/auth/csrf", CancellationToken);
            Assert.Equal(HttpStatusCode.OK, csrfResponse.StatusCode);
            var cookie = csrfResponse.Headers.GetValues("Set-Cookie")
                .Single(value => value.StartsWith("CarTrack.Dev.Antiforgery=", StringComparison.Ordinal)).Split(';')[0];
            var session = Assert.Single(client.DefaultRequestHeaders.GetValues("Cookie"));
            client.DefaultRequestHeaders.Remove("Cookie");
            client.DefaultRequestHeaders.Add("Cookie", $"{session}; {cookie}");
            return (await csrfResponse.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("requestToken").GetString()!;
        }
        var csrf = await AddCsrfAsync(owner);
        var otherCsrf = await AddCsrfAsync(other);
        using var created = await WriteVehicleAsync(owner, HttpMethod.Post, "/api/v1/vehicles",
            new { manufacturerName = "Example", modelName = "Image fixture" }, csrf);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var vehicleId = (await created.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
        var route = $"/api/v1/vehicles/{vehicleId}/images";
        async Task<HttpResponseMessage> UploadAsync(HttpClient client, string filename, string? token)
        {
            var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "VehicleImages", filename), CancellationToken);
            using var request = new HttpRequestMessage(HttpMethod.Post, route + "/upload") { Content = new ByteArrayContent(bytes) };
            request.Content.Headers.ContentType = new("application/octet-stream");
            if (token is not null) request.Headers.Add("X-CSRF-TOKEN", token);
            return await client.SendAsync(request, CancellationToken);
        }
        using (var missing = await UploadAsync(owner, "fixture.jpg", null))
            Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        using (var foreign = await UploadAsync(other, "fixture.jpg", otherCsrf))
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        using (var oversized = await UploadAsync(owner, "oversized.png", csrf))
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, oversized.StatusCode);
        var images = new List<(Guid Id, string Version)>();
        foreach (var (filename, width, height, thumbnailWidth, thumbnailHeight) in new[]
        {
            ("fixture.jpg", 1200, 600, 400, 200), ("fixture.png", 1200, 600, 400, 200),
            ("fixture.webp", 1200, 600, 400, 200), ("fixture.heic", 1200, 600, 400, 200),
            ("portrait.jpg", 600, 1200, 200, 400), ("portrait.png", 600, 1200, 200, 400),
            ("portrait.webp", 600, 1200, 200, 400), ("portrait.heic", 600, 1200, 200, 400),
            ("small.png", 320, 240, 320, 240), ("orientation-gps.jpg", 600, 1200, 200, 400),
        })
        {
            using var uploaded = await UploadAsync(owner, filename, csrf);
            Assert.Equal(HttpStatusCode.Created, uploaded.StatusCode);
            var info = await uploaded.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
            Assert.Equal("Upload", info.GetProperty("source").GetString());
            Assert.Equal(width, info.GetProperty("width").GetInt32());
            Assert.Equal(height, info.GetProperty("height").GetInt32());
            var imageId = info.GetProperty("id").GetGuid();
            images.Add((imageId, uploaded.Headers.ETag!.Tag));
            foreach (var suffix in new[] { "", "?thumbnail=true" })
            {
                using var content = await owner.GetAsync($"{route}/{imageId}/content{suffix}", CancellationToken);
                Assert.Equal(HttpStatusCode.OK, content.StatusCode);
                Assert.Equal("image/webp", content.Content.Headers.ContentType!.MediaType);
                Assert.True(content.Headers.CacheControl!.NoStore);
                var output = await content.Content.ReadAsByteArrayAsync(CancellationToken);
                Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(output, 0, 4));
                Assert.Equal("WEBP", System.Text.Encoding.ASCII.GetString(output, 8, 4));
                Assert.DoesNotContain("Exif", System.Text.Encoding.ASCII.GetString(output));
                var path = $"/tmp/cartrack-test-{imageId:N}-{(suffix.Length == 0 ? "full" : "thumb")}.webp";
                await container.CopyAsync(output, path, uid: 1654, gid: 1654, ct: CancellationToken);
                var header = await container.ExecAsync(["vipsheader", "-a", path], CancellationToken);
                Assert.Equal(0, header.ExitCode);
                Assert.Contains($"width: {(suffix.Length == 0 ? width : thumbnailWidth)}\n", header.Stdout);
                Assert.Contains($"height: {(suffix.Length == 0 ? height : thumbnailHeight)}\n", header.Stdout);
                Assert.DoesNotContain("exif", header.Stdout, StringComparison.OrdinalIgnoreCase);
                await container.ExecAsync(["rm", "-f", path], CancellationToken);
            }
            using var readForeign = await other.GetAsync($"{route}/{imageId}/content", CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, readForeign.StatusCode);
        }
        using (var foreignGallery = await other.GetAsync(route, CancellationToken))
            Assert.Equal(HttpStatusCode.NotFound, foreignGallery.StatusCode);
        var gallery = await owner.GetFromJsonAsync<JsonElement>(route, CancellationToken);
        Assert.Equal(images[0].Id, gallery.GetProperty("mainImageId").GetGuid());
        var selected = images[^1];
        using var primary = await WriteVehicleAsync(owner, HttpMethod.Put, $"{route}/{selected.Id}/primary", new { isPrimary = true }, csrf, selected.Version);
        Assert.Equal(HttpStatusCode.OK, primary.StatusCode);
        gallery = await owner.GetFromJsonAsync<JsonElement>(route, CancellationToken);
        Assert.Equal(selected.Id, gallery.GetProperty("mainImageId").GetGuid());
        using (var owned = await WriteVehicleAsync(owner, HttpMethod.Post, $"/api/v1/vehicles/{vehicleId}/ownership-periods",
            new { from = new { year = 2020 }, status = "Current", type = "Ownership" }, csrf))
            Assert.Equal(HttpStatusCode.Created, owned.StatusCode);
        using (var driven = await WriteVehicleAsync(owner, HttpMethod.Post, $"/api/v1/vehicles/{vehicleId}/driving-events",
            new { date = new { year = 2021 }, manualDistanceKm = 2 }, csrf))
            Assert.Equal(HttpStatusCode.Created, driven.StatusCode);
        foreach (var listRoute in new[] { "/api/v1/vehicles", "/api/v1/garage?current=true" })
        {
            var list = await owner.GetFromJsonAsync<JsonElement>(listRoute, CancellationToken);
            Assert.Equal(selected.Id, Assert.Single(list.GetProperty("vehicles").EnumerateArray()).GetProperty("mainImageId").GetGuid());
            Assert.Equal(0, (await other.GetFromJsonAsync<JsonElement>(listRoute, CancellationToken)).GetProperty("vehicles").GetArrayLength());
        }
        var timeline = await owner.GetFromJsonAsync<JsonElement>("/api/v1/history", CancellationToken);
        Assert.All(timeline.GetProperty("entries").EnumerateArray(), entry => Assert.Equal(selected.Id, entry.GetProperty("mainImageId").GetGuid()));
        using (var global = await WriteVehicleAsync(owner, HttpMethod.Post, "/api/v1/search", new { text = "Image fixture" }, csrf))
        {
            Assert.Equal(HttpStatusCode.OK, global.StatusCode);
            var results = await global.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
            Assert.Equal(selected.Id, Assert.Single(results.GetProperty("private").GetProperty("vehicles").EnumerateArray()).GetProperty("mainImageId").GetGuid());
        }
        using (var stale = await WriteVehicleAsync(owner, HttpMethod.Delete, $"{route}/{selected.Id}", null, csrf, selected.Version))
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using (var removed = await WriteVehicleAsync(owner, HttpMethod.Delete, $"{route}/{selected.Id}", null, csrf, primary.Headers.ETag!.Tag))
            Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        gallery = await owner.GetFromJsonAsync<JsonElement>(route, CancellationToken);
        Assert.Equal(images[0].Id, gallery.GetProperty("mainImageId").GetGuid());
        Assert.Equal(images.Count - 1, gallery.GetProperty("images").GetArrayLength());

        // Exercise the real decoder for a portable roundtrip with the runtime image, including a
        // structurally valid but undecodable WebP that passes the archive's header checks.
        var exportRoute = $"/api/v1/vehicles/{vehicleId}/profile-export";
        using (var denied = await other.GetAsync(exportRoute, CancellationToken))
            Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        var archiveBytes = await owner.GetByteArrayAsync(exportRoute, CancellationToken);
        async Task<HttpResponseMessage> ImportArchive(byte[] bytes)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/vehicles/profile-import") { Content = new ByteArrayContent(bytes) };
            request.Content.Headers.ContentType = new("application/zip");
            request.Headers.Add("X-CSRF-TOKEN", otherCsrf);
            return await other.SendAsync(request, CancellationToken);
        }
        using var buffer = new MemoryStream();
        using (var originalArchive = new ZipArchive(new MemoryStream(archiveBytes)))
        using (var corruptArchive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var manifest = JsonDocument.Parse(originalArchive.GetEntry("profile.json")!.Open());
            var firstImage = manifest.RootElement.GetProperty("images")[0];
            foreach (var originalEntry in originalArchive.Entries)
            {
                using var output = corruptArchive.CreateEntry(originalEntry.FullName).Open();
                using var input = originalEntry.Open();
                if (originalEntry.FullName == "images/0000.webp")
                {
                    // Copy just the RIFF and VP8 header, with consistent chunk and container lengths.
                    var fixture = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "VehicleImages", "portable.webp"), CancellationToken);
                    var invalid = fixture[..30];
                    BinaryPrimitives.WriteUInt32LittleEndian(invalid.AsSpan(4, 4), 22);
                    BinaryPrimitives.WriteUInt32LittleEndian(invalid.AsSpan(16, 4), 10);
                    BinaryPrimitives.WriteUInt16LittleEndian(invalid.AsSpan(26, 2), firstImage.GetProperty("width").GetUInt16());
                    BinaryPrimitives.WriteUInt16LittleEndian(invalid.AsSpan(28, 2), firstImage.GetProperty("height").GetUInt16());
                    await output.WriteAsync(invalid, CancellationToken);
                }
                else await input.CopyToAsync(output, CancellationToken);
            }
        }
        using (var invalid = await ImportArchive(buffer.ToArray()))
        {
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            var problem = await invalid.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
            Assert.Equal("image_invalid_format", problem.GetProperty("code").GetString());
        }
        var otherVehicles = await other.GetFromJsonAsync<JsonElement>("/api/v1/vehicles", CancellationToken);
        Assert.Equal(0, otherVehicles.GetProperty("total").GetInt64());
        using var imported = await ImportArchive(archiveBytes);
        Assert.Equal(HttpStatusCode.Created, imported.StatusCode);
        var importedId = (await imported.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
        var importedGallery = await other.GetFromJsonAsync<JsonElement>($"/api/v1/vehicles/{importedId}/images", CancellationToken);
        Assert.Equal(images.Count - 1, importedGallery.GetProperty("images").GetArrayLength());
    }

    [Fact]
    public async Task WikimediaSelectionUsesOnlyPublicCatalogDataAndPersistsLicensedContentAfterExplicitSelection()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "VehicleImages", "fixture.webp"), CancellationToken);
        var upstream = new WikimediaFixtureHandler(bytes);
        await using var host = CreateHost(connectionString, new TestClock()).WithWebHostBuilder(builder => builder
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["VehicleImages:WikimediaContact"] = "tests@example.invalid",
            }))
            .ConfigureServices(services =>
            {
                services.AddHttpClient<WikimediaImageProvider>().ConfigurePrimaryHttpMessageHandler(() => upstream);
                services.AddSingleton<IVehicleImageProcessor, FixtureImageProcessor>();
            }));
        using var owner = CreateBrowserClient(host);
        using var other = CreateBrowserClient(host);
        using var ownerLogin = await LoginAsync(owner, "basic");
        using var otherLogin = await LoginAsync(other, "administrator");
        Assert.Equal(HttpStatusCode.Redirect, ownerLogin.Callback.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, otherLogin.Callback.StatusCode);
        var csrf = (await owner.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        var otherCsrf = (await other.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        var hash = new string('0', 64);
        const string catalogProvider = "meterapp/vehicle-db";
        var make = new CatalogManufacturer { Provider = catalogProvider, ExternalId = 1, Name = "Public Make", ContentHash = hash };
        var type = new CatalogVehicleType { Provider = catalogProvider, ExternalId = 2, Name = "Public Type", ContentHash = hash };
        var model = new CatalogModel { Provider = catalogProvider, ExternalModelId = 3, ExternalVehicleTypeId = 2, ExternalMakeId = 1,
            ManufacturerId = make.Id, VehicleTypeId = type.Id, Name = "Public Model", MakeName = make.Name, FirstYear = 2020, LastYear = 2020, YearCount = 1, ContentHash = hash };
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            db.AddRange(make, type, model);
            await db.SaveChangesAsync(CancellationToken);
        }
        async Task<string> VehicleAsync(HttpClient client, string? token, Guid? modelId)
        {
            using var response = await WriteVehicleAsync(client, HttpMethod.Post, "/api/v1/vehicles", new
            {
                manufacturerName = "Private Make", modelName = "Private Model", catalogModelId = modelId,
                vin = "FIKTIV 123", confirmHistoricalVin = true, nickname = "Private nickname", notes = "Private notes",
            }, token);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid().ToString();
        }
        var route = $"/api/v1/vehicles/{await VehicleAsync(owner, csrf, model.Id)}/images";
        var otherRoute = $"/api/v1/vehicles/{await VehicleAsync(other, otherCsrf, model.Id)}/images";
        // An unauthenticated/foreign vehicle route is rejected before any external request.
        using (var foreign = await WriteVehicleAsync(other, HttpMethod.Post, route + "/wikimedia/search", null, otherCsrf))
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Empty(upstream.Requests);
        async Task<string> SearchAsync(HttpClient client, string? token, string target)
        {
            using var response = await WriteVehicleAsync(client, HttpMethod.Post, target + "/wikimedia/search", null, token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var results = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
            var candidate = Assert.Single(results.EnumerateArray());
            Assert.Equal("CC BY-SA 4.0", candidate.GetProperty("attribution").GetProperty("licenseName").GetString());
            Assert.Equal("Fictional artist", candidate.GetProperty("attribution").GetProperty("author").GetString());
            Assert.StartsWith("data:image/webp;base64,", candidate.GetProperty("previewDataUrl").GetString());
            return candidate.GetProperty("token").GetString()!;
        }
        var selection = await SearchAsync(owner, csrf, route);
        Assert.Contains(upstream.Requests, uri => Uri.UnescapeDataString(uri.Query).Contains("Public Make Public Model"));
        Assert.DoesNotContain(upstream.Requests, uri => Uri.UnescapeDataString(uri.AbsoluteUri).Contains("Private", StringComparison.OrdinalIgnoreCase) || uri.AbsoluteUri.Contains("FIKTIV"));
        Assert.DoesNotContain(upstream.Requests, uri => uri.Host == "example.invalid");
        Assert.All(upstream.Requests.Where(uri => uri.Host is "upload.wikimedia.org" or "thumb.wikimedia.org"), uri => Assert.Empty(uri.Query));
        var before = await owner.GetFromJsonAsync<JsonElement>(route, CancellationToken);
        Assert.Equal(0, before.GetProperty("images").GetArrayLength());
        var requestsBefore = upstream.Requests.Count;
        using (var stolen = await WriteVehicleAsync(other, HttpMethod.Post, otherRoute + "/wikimedia/import", new { token = selection }, otherCsrf))
            Assert.Equal(HttpStatusCode.Conflict, stolen.StatusCode);
        Assert.Equal(requestsBefore, upstream.Requests.Count);
        upstream.ChangeLicense = true;
        using (var changed = await WriteVehicleAsync(owner, HttpMethod.Post, route + "/wikimedia/import", new { token = selection }, csrf))
            Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        upstream.ChangeLicense = false;
        upstream.ChangeBytes = true;
        using (var changedBytes = await WriteVehicleAsync(owner, HttpMethod.Post, route + "/wikimedia/import", new { token = selection }, csrf))
            Assert.Equal(HttpStatusCode.Conflict, changedBytes.StatusCode);
        upstream.ChangeBytes = false;
        using var imported = await WriteVehicleAsync(owner, HttpMethod.Post, route + "/wikimedia/import", new { token = selection }, csrf);
        Assert.Equal(HttpStatusCode.Created, imported.StatusCode);
        var info = await imported.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var imageId = info.GetProperty("id").GetGuid();
        Assert.Equal("Wikimedia", info.GetProperty("source").GetString());
        var otherSelection = await SearchAsync(other, otherCsrf, otherRoute);
        using (var otherImported = await WriteVehicleAsync(other, HttpMethod.Post, otherRoute + "/wikimedia/import", new { token = otherSelection }, otherCsrf))
            Assert.Equal(HttpStatusCode.Created, otherImported.StatusCode);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            Assert.Equal(2, await db.VehicleImages.CountAsync(CancellationToken));
            Assert.Equal(1, await db.PublicVehicleImageContents.CountAsync(CancellationToken));
        }
        upstream.Unavailable = true;
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/health/live", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/health/ready", CancellationToken)).StatusCode);
        using (var unavailable = await WriteVehicleAsync(owner, HttpMethod.Post, route + "/wikimedia/search", null, csrf))
            Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        var offline = await owner.GetFromJsonAsync<JsonElement>(route, CancellationToken);
        Assert.Equal(imageId, offline.GetProperty("mainImageId").GetGuid());
        Assert.Equal("CC BY-SA 4.0", offline.GetProperty("images")[0].GetProperty("licenseName").GetString());
        using var content = await owner.GetAsync($"{route}/{imageId}/content", CancellationToken);
        Assert.Equal(HttpStatusCode.OK, content.StatusCode);
        Assert.Equal(bytes, await content.Content.ReadAsByteArrayAsync(CancellationToken));
        using var denied = await other.GetAsync($"{route}/{imageId}/content", CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
    }

    private static async Task AssertContainerBuildStatusAsync(HttpClient client)
    {
        using (var spa = await client.GetAsync("/", CancellationToken))
            Assert.Equal(HttpStatusCode.OK, spa.StatusCode);
        using (var live = await client.GetAsync("/health/live", CancellationToken))
            Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        using (var ready = await client.GetAsync("/health/ready", CancellationToken))
            Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        var notices = await client.GetFromJsonAsync<JsonElement>("/licenses/npm/manifest.json", CancellationToken);
        var react = notices.EnumerateArray().Single(package => package.GetProperty("name").GetString() == "react");
        var noticePath = react.GetProperty("files")[0].GetString();
        var notice = await client.GetStringAsync("/licenses/npm/" + noticePath, CancellationToken);
        Assert.Contains("Permission is hereby granted", notice);

        using var response = await client.GetAsync("/api/v1/admin/status", CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var status = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        Assert.Equal("Healthy", status.GetProperty("databaseStatus").GetString());
        var version = status.GetProperty("version").GetString();
        Assert.False(string.IsNullOrWhiteSpace(version));
        var expectedVersion = Environment.GetEnvironmentVariable("CARTRACK_TEST_APP_VERSION");
        if (expectedVersion is not null)
            Assert.Equal(expectedVersion, version);

        var expectedCommit = Environment.GetEnvironmentVariable("CARTRACK_TEST_APP_COMMIT");
        if (expectedCommit is not null)
            Assert.Equal(expectedCommit.Length == 0 ? null : expectedCommit, status.GetProperty("commit").GetString());
    }

    private IContainer CreateApplicationContainer(string image, string connectionString) => new ContainerBuilder(image)
        .WithImagePullPolicy(PullPolicy.Never)
        .WithNetwork(postgres.Network)
        .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
        .WithEnvironment("CatalogSync__Enabled", "false")
        .WithEnvironment("ConnectionStrings__CarTrack", connectionString)
        .WithEnvironment("Authentication__Authority", keycloak.Authority)
        .WithEnvironment("Authentication__ClientId", KeycloakFixture.ClientId)
        .WithEnvironment("Authentication__ClientSecret", keycloak.ClientSecret)
        .WithEnvironment("App__PublicUrl", KeycloakFixture.DevelopmentPublicUrl)
        .WithPortBinding(8080, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(8080)
            .ForPath("/health/ready"), strategy => strategy.WithTimeout(TimeSpan.FromMinutes(2))))
        .Build();

    private static HttpClient CreateContainerClient(IContainer container, string cookie)
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            BaseAddress = new UriBuilder("http", container.Hostname, container.GetMappedPublicPort(8080)).Uri,
        };
        client.DefaultRequestHeaders.Add("Cookie", cookie);
        return client;
    }

    [Fact]
    public async Task DevelopmentLoopbackHttpUsesSeparateCookiesAndRealQueryModeLoginAndLogout()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock(), developmentHttp: true);
        using var client = CreateBrowserClient(host, new Uri(KeycloakFixture.DevelopmentPublicUrl));
        var oidc = host.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get("Keycloak");
        Assert.Equal("query", oidc.ResponseMode);
        Assert.Equal(SameSiteMode.Lax, oidc.CorrelationCookie.SameSite);
        Assert.Equal(SameSiteMode.Lax, oidc.NonceCookie.SameSite);
        Assert.True(oidc.RequireHttpsMetadata);

        using var login = await LoginAsync(client, "basic");
        Assert.Equal(HttpStatusCode.Redirect, login.Callback.StatusCode);
        var cookie = login.Callback.Headers.GetValues("Set-Cookie").Single(value =>
            value.StartsWith("CarTrack.Dev.Session=", StringComparison.Ordinal));
        Assert.DoesNotContain("; secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        await GetMeAsync(client);

        using var csrfResponse = await client.GetAsync("/auth/csrf", CancellationToken);
        Assert.Equal(HttpStatusCode.OK, csrfResponse.StatusCode);
        var csrfCookie = csrfResponse.Headers.GetValues("Set-Cookie").Single(value =>
            value.StartsWith("CarTrack.Dev.Antiforgery=", StringComparison.Ordinal));
        Assert.DoesNotContain("; secure", csrfCookie, StringComparison.OrdinalIgnoreCase);
        var csrf = await csrfResponse.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        using var logout = await client.PostAsync("/auth/logout", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = csrf.GetProperty("requestToken").GetString()!,
        }), CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        var location = logout.Headers.Location!;
        AssertKeycloakOrigin(location);
        Assert.Equal($"{KeycloakFixture.DevelopmentPublicUrl}/signout-callback-oidc",
            QueryHelpers.ParseQuery(location.Query)["post_logout_redirect_uri"].ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/me", CancellationToken)).StatusCode);
        await CompleteProviderLogoutAsync(client, login.KeycloakBrowser, location);
    }

    [Theory]
    [InlineData("basic", true, false)]
    [InlineData("administrator", true, true)]
    [InlineData("admin-only", false, false)]
    [InlineData("realm-user", false, false)]
    [InlineData("other-user", false, false)]
    [InlineData("no-role", false, false)]
    public async Task LoginRequiresTheCarTrackClientUserRole(string username, bool allowed, bool admin)
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        using var logs = new CapturedLogs();
        await using var host = CreateHost(connectionString, new TestClock())
            .WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        using var client = CreateBrowserClient(host);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/me", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/status", CancellationToken)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/catalog/status", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/catalog/runs", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/v1/admin/catalog/sync", null, CancellationToken)).StatusCode);

        using var login = await LoginAsync(client, username);
        Assert.Equal(allowed ? HttpStatusCode.Redirect : HttpStatusCode.Forbidden, login.Callback.StatusCode);
        if (!allowed)
            Assert.Contains(logs.Messages, message => message == "Keycloak login rejected: required CarTrack client user role is missing.");
        using var result = await client.GetAsync("/api/v1/me", CancellationToken);
        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, result.StatusCode);
        using var adminStatus = await client.GetAsync("/api/v1/admin/status", CancellationToken);
        Assert.Equal(!allowed ? HttpStatusCode.Unauthorized : admin ? HttpStatusCode.OK : HttpStatusCode.Forbidden,
            adminStatus.StatusCode);
        using var modelDetails = await client.GetAsync($"/api/v1/catalog/models/{Guid.CreateVersion7()}", CancellationToken);
        Assert.Equal(allowed ? HttpStatusCode.NotFound : HttpStatusCode.Unauthorized, modelDetails.StatusCode);
        using var search = await client.GetAsync("/api/v1/catalog/search?q=fixture", CancellationToken);
        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, search.StatusCode);
        using var types = await client.GetAsync("/api/v1/me/preferences/vehicle-types", CancellationToken);
        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, types.StatusCode);
        using var catalogStatus = await client.GetAsync("/api/v1/catalog/status", CancellationToken);
        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, catalogStatus.StatusCode);
        using var catalogRuns = await client.GetAsync("/api/v1/admin/catalog/runs", CancellationToken);
        Assert.Equal(!allowed ? HttpStatusCode.Unauthorized : admin ? HttpStatusCode.OK : HttpStatusCode.Forbidden,
            catalogRuns.StatusCode);
        using var start = await client.PostAsync("/api/v1/admin/catalog/sync", null, CancellationToken);
        Assert.Equal(!allowed ? HttpStatusCode.Unauthorized : admin ? HttpStatusCode.BadRequest : HttpStatusCode.Forbidden,
            start.StatusCode);
        if (allowed && admin)
        {
            var status = await adminStatus.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(status.GetProperty("version").GetString()));
            Assert.Equal("Healthy", status.GetProperty("databaseStatus").GetString());
            Assert.True(status.TryGetProperty("commit", out _));
        }

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        Assert.Equal(allowed ? 1 : 0, await db.Users.CountAsync(CancellationToken));
        if (!allowed)
            return;

        var me = await result.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        Assert.Equal(admin, me.GetProperty("isAdmin").GetBoolean());
        Assert.Equal(7, me.GetProperty("id").GetGuid().Version);
        AssertReferenceOnlyCookie(host.Services, login.Callback);
    }

    [Fact]
    public async Task CatalogAdminCanStartAnImportAndUsersSeeOnlyTheAppliedRelease()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var upstream = new FixtureGitHub();
        upstream.SetRelease(1, "1.0.0", "Fiktiv A");
        await using var host = CreateHost(connectionString, new TestClock()).WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddHttpClient("MeterAppGitHub")
                .ConfigurePrimaryHttpMessageHandler(() => upstream)));
        using var user = CreateBrowserClient(host);
        using var admin = CreateBrowserClient(host);
        using var userLogin = await LoginAsync(user, "basic");
        using var adminLogin = await LoginAsync(admin, "administrator");
        Assert.Equal(HttpStatusCode.Redirect, userLogin.Callback.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, adminLogin.Callback.StatusCode);
        var userCsrf = (await user.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        var adminCsrf = (await admin.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        var initial = await user.GetFromJsonAsync<JsonElement>("/api/v1/catalog/status", CancellationToken);
        Assert.False(initial.GetProperty("available").GetBoolean());
        Assert.Equal(JsonValueKind.Null, initial.GetProperty("licenseUrl").ValueKind);

        using (var forbidden = await StartCatalogSyncAsync(user, userCsrf))
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(0, upstream.MetadataRequests);
        var pause = upstream.PauseNextArchive();
        try
        {
            using var started = await StartCatalogSyncAsync(admin, adminCsrf);
            Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
            await pause.Entered.Task.WaitAsync(CancellationToken);
            using var busy = await StartCatalogSyncAsync(admin, adminCsrf);
            Assert.Equal(HttpStatusCode.Conflict, busy.StatusCode);
            Assert.Equal("catalog_sync_busy", (await busy.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString());
            var history = await admin.GetFromJsonAsync<JsonElement>("/api/v1/admin/catalog/runs", CancellationToken);
            Assert.Equal("Running", history.GetProperty("runs")[0].GetProperty("status").GetString());
            Assert.False((await user.GetFromJsonAsync<JsonElement>("/api/v1/catalog/status", CancellationToken)).GetProperty("available").GetBoolean());
        }
        finally
        {
            pause.Continue.TrySetResult();
        }
        await WaitForCatalogRunAsync(admin, "Applied");
        var applied = await user.GetFromJsonAsync<JsonElement>("/api/v1/catalog/status", CancellationToken);
        Assert.True(applied.GetProperty("available").GetBoolean());
        Assert.Equal("v1.0.0", applied.GetProperty("version").GetString());
        Assert.Equal("https://github.com/MeterApp/vehicle-db/blob/v1.0.0/DATA-LICENSE.md", applied.GetProperty("licenseUrl").GetString());
        Assert.Equal(1, applied.GetProperty("missingEvidenceSources").GetInt64());
        Assert.False(applied.TryGetProperty("failureCategory", out _));
        Guid privateVehicleId;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            var modelId = await db.CatalogModels.Select(model => model.Id).SingleAsync(CancellationToken);
            var model = await user.GetFromJsonAsync<JsonElement>($"/api/v1/catalog/models/{modelId}", CancellationToken);
            Assert.Equal("Fiktiv A", model.GetProperty("model").GetProperty("name").GetString());
            Assert.Equal(2020, model.GetProperty("modelYears")[0].GetProperty("year").GetInt64());
            Assert.Equal("Fiktive Identität", model.GetProperty("identities")[0].GetProperty("name").GetString());
            var evidence = model.GetProperty("evidence")[0];
            Assert.False(evidence.GetProperty("hasSourceMetadata").GetBoolean());
            Assert.Equal("missing-source", evidence.GetProperty("externalSourceId").GetString());
            Assert.Equal(JsonValueKind.Null, evidence.GetProperty("source").ValueKind);
            var modelYearId = model.GetProperty("modelYears")[0].GetProperty("id").GetGuid();
            using var createdVehicle = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles", new
            {
                manufacturerName = "Fiktive Auswahl", modelName = "Fiktive Auswahl", catalogModelId = modelId,
                catalogModelYearId = modelYearId,
            }, userCsrf);
            Assert.Equal(HttpStatusCode.Created, createdVehicle.StatusCode);
            var privateVehicle = await createdVehicle.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
            privateVehicleId = privateVehicle.GetProperty("id").GetGuid();
            Assert.Equal("Fiktiv A", privateVehicle.GetProperty("modelName").GetString());
            Assert.Equal(2020, privateVehicle.GetProperty("modelYear").GetInt32());
        }

        // The next upstream release fails. The previous applied version remains the one presented to users.
        upstream.SetRelease(2, "2.0.0", "Fiktiv B");
        upstream.FailNextArchive = true;
        using (var started = await StartCatalogSyncAsync(admin, adminCsrf))
            Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        var failed = await WaitForCatalogRunAsync(admin, "Failed");
        Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/health/live", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/health/ready", CancellationToken)).StatusCode);
        Assert.Equal("Network", failed.GetProperty("failureCategory").GetString());
        Assert.Equal("v2.0.0", failed.GetProperty("releaseTag").GetString());
        var retained = await user.GetFromJsonAsync<JsonElement>("/api/v1/catalog/status", CancellationToken);
        Assert.Equal("v1.0.0", retained.GetProperty("version").GetString());
        var page = await admin.GetFromJsonAsync<JsonElement>("/api/v1/admin/catalog/runs?page=2&limit=1", CancellationToken);
        Assert.Equal(2, page.GetProperty("total").GetInt64());
        Assert.Equal("Applied", page.GetProperty("runs")[0].GetProperty("status").GetString());
        using var invalidPage = await admin.GetAsync("/api/v1/admin/catalog/runs?page=0", CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);

        // Applying the replacement changes the shared catalog, but never rewrites the private snapshot.
        using (var retried = await StartCatalogSyncAsync(admin, adminCsrf))
            Assert.Equal(HttpStatusCode.Accepted, retried.StatusCode);
        await WaitForCatalogRunAsync(admin, "Applied");
        var privateSnapshot = await user.GetFromJsonAsync<JsonElement>($"/api/v1/vehicles/{privateVehicleId}", CancellationToken);
        Assert.Equal("Fiktiv A", privateSnapshot.GetProperty("modelName").GetString());
        var catalogModelId = privateSnapshot.GetProperty("catalogModelId").GetGuid();
        var current = await user.GetFromJsonAsync<JsonElement>($"/api/v1/catalog/models/{catalogModelId}", CancellationToken);
        Assert.Equal("Fiktiv B", current.GetProperty("model").GetProperty("name").GetString());
    }

    private static async Task<HttpResponseMessage> StartCatalogSyncAsync(HttpClient client, string csrf)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/catalog/sync");
        request.Headers.Add("X-CSRF-TOKEN", csrf);
        return await client.SendAsync(request, CancellationToken);
    }

    private static async Task<JsonElement> WaitForCatalogRunAsync(HttpClient admin, string status)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        while (true)
        {
            var history = await admin.GetFromJsonAsync<JsonElement>("/api/v1/admin/catalog/runs?limit=1", timeout.Token);
            var run = history.GetProperty("runs")[0];
            if (run.GetProperty("status").GetString() == status)
                return run;
            await Task.Delay(TimeSpan.FromMilliseconds(50), timeout.Token);
        }
    }

    [Fact]
    public async Task CatalogSearchAppliesPersonalTypePreferencesIncludingAnExplicitlyEmptySelection()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock());
        using var user = CreateBrowserClient(host);
        using var admin = CreateBrowserClient(host);
        using var userLogin = await LoginAsync(user, "basic");
        using var adminLogin = await LoginAsync(admin, "administrator");
        Assert.Equal(HttpStatusCode.Redirect, userLogin.Callback.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, adminLogin.Callback.StatusCode);
        var csrf = (await user.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        var provider = "meterapp/vehicle-db";
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            var hash = new string('0', 64);
            var make = new CatalogManufacturer { Provider = provider, ExternalId = 1, Name = "Fiktiver Hersteller", ContentHash = hash };
            db.Add(make);
            foreach (var id in new long[] { 1, 2, 3, 5, 7, 10001, 10002 })
            {
                var type = new CatalogVehicleType { Provider = provider, ExternalId = id, Name = $"Fiktiver Typ {id}", ContentHash = hash };
                db.Add(type);
                db.Add(new CatalogModel
                {
                    Provider = provider, ExternalModelId = 2, ExternalVehicleTypeId = id, ExternalMakeId = make.ExternalId,
                    ManufacturerId = make.Id, VehicleTypeId = type.Id, Name = "Fiktives Modell", MakeName = make.Name,
                    FirstYear = 2020, LastYear = 2020, YearCount = 1, ContentHash = hash,
                });
            }
            await db.SaveChangesAsync(CancellationToken);
        }
        var preferences = await user.GetFromJsonAsync<JsonElement>("/api/v1/me/preferences/vehicle-types", CancellationToken);
        Assert.Equal(7, preferences.GetArrayLength());
        Assert.Equal(4, preferences.EnumerateArray().Count(type => type.GetProperty("enabled").GetBoolean()));
        var motorcycle = preferences.EnumerateArray().Single(type => type.GetProperty("externalId").GetInt64() == 1).GetProperty("id").GetGuid();
        var bus = preferences.EnumerateArray().Single(type => type.GetProperty("externalId").GetInt64() == 5).GetProperty("id").GetGuid();
        var initial = await user.GetFromJsonAsync<JsonElement>("/api/v1/catalog/search?q=fiktiv%20modell", CancellationToken);
        Assert.Equal(4, initial.GetProperty("total").GetInt64());
        using var personal = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles/capture", new
        {
            newVehicle = new { manufacturerName = "Fiktiver Hersteller", modelName = "Fiktives Modell", vin = "FIKTIV 123", confirmHistoricalVin = true, nickname = "Beispiel" },
            driving = new { }, observation = new { countryCode = "DE", displayValue = "ZZ-FX 45" },
        }, csrf);
        Assert.Equal(HttpStatusCode.Created, personal.StatusCode);
        var personalId = (await personal.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("vehicleId").GetGuid();
        const string globalRoute = "/api/v1/search";
        using (var noCsrf = await WriteVehicleAsync(user, HttpMethod.Post, globalRoute, new { text = "fiktiv" }, null))
            Assert.Equal(HttpStatusCode.BadRequest, noCsrf.StatusCode);
        using (var global = await WriteVehicleAsync(user, HttpMethod.Post, globalRoute, new { text = "fiktiv modell" }, csrf))
        {
            Assert.Equal(HttpStatusCode.OK, global.StatusCode);
            var results = await global.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
            Assert.Equal(4, results.GetProperty("catalog").GetProperty("total").GetInt64());
            Assert.Equal(1, results.GetProperty("private").GetProperty("total").GetInt64());
        }
        foreach (var query in new[] { "fiktiv 123", "zz fx45", "beispiel" })
        {
            using var found = await WriteVehicleAsync(user, HttpMethod.Post, globalRoute, new { text = query }, csrf);
            Assert.Equal(HttpStatusCode.OK, found.StatusCode);
            var results = await found.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
            Assert.Equal(personalId, results.GetProperty("private").GetProperty("vehicles")[0].GetProperty("id").GetGuid());
        }
        using (var wildcard = await WriteVehicleAsync(user, HttpMethod.Post, globalRoute, new { text = "%" }, csrf))
            Assert.Equal(0, (await wildcard.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("private").GetProperty("total").GetInt64());
        var adminCsrf = (await admin.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        using (var foreign = await WriteVehicleAsync(admin, HttpMethod.Post, globalRoute, new { text = "fiktiv modell" }, adminCsrf))
        {
            var results = await foreign.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
            Assert.Equal(4, results.GetProperty("catalog").GetProperty("total").GetInt64());
            Assert.Equal(0, results.GetProperty("private").GetProperty("total").GetInt64());
        }
        using (var missing = await SetCatalogTypeAsync(user, motorcycle, false, null))
            Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        using (var toggled = await SetCatalogTypeAsync(user, motorcycle, false, csrf))
            Assert.Equal(HttpStatusCode.NoContent, toggled.StatusCode);
        using (var enabled = await SetCatalogTypeAsync(user, bus, true, csrf))
            Assert.Equal(HttpStatusCode.NoContent, enabled.StatusCode);
        using (var unknown = await SetCatalogTypeAsync(user, Guid.CreateVersion7(), true, csrf))
            Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        var filtered = await user.GetFromJsonAsync<JsonElement>("/api/v1/catalog/search?q=modell", CancellationToken);
        var filteredTypes = filtered.GetProperty("models").EnumerateArray().Select(model => model.GetProperty("vehicleTypeId").GetGuid()).ToArray();
        Assert.Contains(bus, filteredTypes);
        Assert.DoesNotContain(motorcycle, filteredTypes);
        var unaffected = await admin.GetFromJsonAsync<JsonElement>("/api/v1/catalog/search?q=modell", CancellationToken);
        var adminTypes = unaffected.GetProperty("models").EnumerateArray().Select(model => model.GetProperty("vehicleTypeId").GetGuid()).ToArray();
        Assert.Contains(motorcycle, adminTypes);
        Assert.DoesNotContain(bus, adminTypes);
        foreach (var type in preferences.EnumerateArray())
        {
            using var disabled = await SetCatalogTypeAsync(user, type.GetProperty("id").GetGuid(), false, csrf);
            Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        }
        var empty = await user.GetFromJsonAsync<JsonElement>("/api/v1/catalog/search?q=modell", CancellationToken);
        Assert.Equal(0, empty.GetProperty("total").GetInt64());
        using (var global = await WriteVehicleAsync(user, HttpMethod.Post, globalRoute, new { text = "modell" }, csrf))
        {
            var results = await global.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
            Assert.Equal(0, results.GetProperty("catalog").GetProperty("total").GetInt64());
            Assert.Equal(1, results.GetProperty("private").GetProperty("total").GetInt64());
        }
        Assert.Equal(4, (await admin.GetFromJsonAsync<JsonElement>("/api/v1/catalog/search?q=modell", CancellationToken)).GetProperty("total").GetInt64());
        using var invalidPage = await user.GetAsync("/api/v1/catalog/search?page=0", CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);
    }

    private static async Task<HttpResponseMessage> SetCatalogTypeAsync(HttpClient client, Guid id, bool enabled, string? csrf)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/me/preferences/vehicle-types/{id}")
        {
            Content = JsonContent.Create(new { enabled }),
        };
        if (csrf is not null)
            request.Headers.Add("X-CSRF-TOKEN", csrf);
        return await client.SendAsync(request, CancellationToken);
    }

    [Fact]
    public async Task VehicleApiProtectsPrivateProfilesAndRejectsDuplicateVinAndStaleUpdates()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock());
        using var user = CreateBrowserClient(host);
        using var admin = CreateBrowserClient(host);
        var profile = new { manufacturerName = "Fiktiver Hersteller", modelName = "Fiktives Modell" };
        using (var anonymous = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles", profile, null))
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var userLogin = await LoginAsync(user, "basic");
        using var adminLogin = await LoginAsync(admin, "administrator");
        Assert.Equal(HttpStatusCode.Redirect, userLogin.Callback.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, adminLogin.Callback.StatusCode);
        var userCsrf = (await user.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        var adminCsrf = (await admin.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        using (var missing = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles", profile, null))
            Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        using (var future = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles",
            new { profile.manufacturerName, profile.modelName, buildYear = 9999 }, userCsrf))
        {
            Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
            Assert.Equal("future_vehicle_date", (await future.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString());
        }
        using (var unconfirmed = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles",
            new { profile.manufacturerName, profile.modelName, vin = "fiktiv 42" }, userCsrf))
        {
            Assert.Equal(HttpStatusCode.BadRequest, unconfirmed.StatusCode);
            Assert.Equal("historical_vin_confirmation_required", (await unconfirmed.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString());
        }
        var confirmed = new { profile.manufacturerName, profile.modelName, vin = "fiktiv 42", confirmHistoricalVin = true,
            buildYear = 2021, firstRegistration = new { year = 2020, month = 6 } };
        using var created = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles", confirmed, userCsrf);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var detail = await created.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var id = detail.GetProperty("id").GetGuid();
        var version = created.Headers.ETag!.Tag;
        var route = $"/api/v1/vehicles/{id}";
        Assert.Equal(7, id.Version);
        Assert.Equal($"\"{detail.GetProperty("version").GetGuid():D}\"", version);
        Assert.Equal("FIKTIV42", detail.GetProperty("vin").GetString());
        Assert.Equal(6, detail.GetProperty("firstRegistration").GetProperty("month").GetInt32());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("firstRegistration").GetProperty("day").ValueKind);
        Assert.Equal("registration_before_build_year", detail.GetProperty("warnings")[0].GetString());
        using (var duplicate = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles", confirmed, userCsrf))
        {
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
            var conflict = await duplicate.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
            Assert.Equal("duplicate_vin", conflict.GetProperty("code").GetString());
            Assert.Equal(id, conflict.GetProperty("existingVehicleId").GetGuid());
        }
        using (var sameVinOtherOwner = await WriteVehicleAsync(admin, HttpMethod.Post, "/api/v1/vehicles", confirmed, adminCsrf))
            Assert.Equal(HttpStatusCode.Created, sameVinOtherOwner.StatusCode);
        using (var forbidden = await admin.GetAsync(route, CancellationToken))
            Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
        using (var forbiddenWrite = await WriteVehicleAsync(admin, HttpMethod.Put, route, confirmed, adminCsrf, version))
            Assert.Equal(HttpStatusCode.NotFound, forbiddenWrite.StatusCode);
        var list = await user.GetFromJsonAsync<JsonElement>("/api/v1/vehicles", CancellationToken);
        Assert.Equal(1, list.GetProperty("total").GetInt64());
        Assert.Equal(id, list.GetProperty("vehicles")[0].GetProperty("id").GetGuid());
        Assert.False(list.GetProperty("vehicles")[0].TryGetProperty("vin", out _));
        using (var missingVersion = await WriteVehicleAsync(user, HttpMethod.Put, route, confirmed, userCsrf))
            Assert.Equal(HttpStatusCode.PreconditionRequired, missingVersion.StatusCode);
        var change = new { profile.manufacturerName, profile.modelName, vin = "FIKTIV42", color = "Blau",
            buildYear = 2021, firstRegistration = new { year = 2020, month = 6 } };
        using var updated = await WriteVehicleAsync(user, HttpMethod.Put, route, change, userCsrf, version);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.NotEqual(version, updated.Headers.ETag!.Tag);
        using (var stale = await WriteVehicleAsync(user, HttpMethod.Put, route, confirmed, userCsrf, version))
        {
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
            Assert.Equal("vehicle_version_conflict", (await stale.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString());
        }
        var retained = await user.GetFromJsonAsync<JsonElement>(route, CancellationToken);
        Assert.Equal("Blau", retained.GetProperty("color").GetString());
        Assert.Equal("FIKTIV42", retained.GetProperty("vin").GetString());
        using var vinLookup = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles/lookup", new { vin = "fiktiv 42" }, userCsrf);
        Assert.Equal(id, (await vinLookup.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("vinVehicle").GetProperty("id").GetGuid());
        using var otherVin = await WriteVehicleAsync(admin, HttpMethod.Post, "/api/v1/vehicles/lookup", new { vin = "fiktiv 42" }, adminCsrf);
        Assert.NotEqual(id, (await otherVin.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("vinVehicle").GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task TechnicalDetailsKeepOptionalCategoriesAndRejectForeignAndStaleWrites()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock());
        using var user = CreateBrowserClient(host);
        using var admin = CreateBrowserClient(host);
        using var userLogin = await LoginAsync(user, "basic");
        using var adminLogin = await LoginAsync(admin, "administrator");
        var userCsrf = (await user.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        var adminCsrf = (await admin.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        using var vehicle = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles",
            new { manufacturerName = "Example", modelName = "Fixture" }, userCsrf);
        Assert.Equal(HttpStatusCode.Created, vehicle.StatusCode);
        var id = (await vehicle.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
        var route = $"/api/v1/vehicles/{id}/technical-details";
        using (var absent = await user.GetAsync(route, CancellationToken))
            Assert.Equal(HttpStatusCode.NotFound, absent.StatusCode);
        var profile = new { powertrainType = "plugInHybrid", energySources = new[] { "gasoline", "electricity" }, powerKw = 120.5m };
        using (var foreignCreate = await WriteVehicleAsync(admin, HttpMethod.Post, route, profile, adminCsrf))
            Assert.Equal(HttpStatusCode.NotFound, foreignCreate.StatusCode);
        using (var bad = await WriteVehicleAsync(user, HttpMethod.Post, route, new { powertrainType = 1 }, userCsrf))
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        using (var noCsrf = await WriteVehicleAsync(user, HttpMethod.Post, route, profile, null))
            Assert.Equal(HttpStatusCode.BadRequest, noCsrf.StatusCode);
        using var created = await WriteVehicleAsync(user, HttpMethod.Post, route, profile, userCsrf);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var version = created.Headers.ETag!.Tag;
        using (var foreign = await admin.GetAsync(route, CancellationToken))
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        using (var duplicate = await WriteVehicleAsync(user, HttpMethod.Post, route, profile, userCsrf))
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var saved = (await user.GetFromJsonAsync<JsonElement>(route, CancellationToken)).GetProperty("profile");
        Assert.Equal("plugInHybrid", saved.GetProperty("powertrainType").GetString());
        Assert.Equal(120.5m, saved.GetProperty("powerKw").GetDecimal());
        Assert.Equal(new[] { "gasoline", "electricity" }, saved.GetProperty("energySources").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("driveType").ValueKind);
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("transmission").ValueKind);
        using (var missingVersion = await WriteVehicleAsync(user, HttpMethod.Put, route, profile, userCsrf))
            Assert.Equal(HttpStatusCode.PreconditionRequired, missingVersion.StatusCode);
        using var updated = await WriteVehicleAsync(user, HttpMethod.Put, route,
            new { transmission = "other", otherTransmissionDescription = "Experimental", profile.energySources }, userCsrf, version);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.NotEqual(version, updated.Headers.ETag!.Tag);
        using (var stale = await WriteVehicleAsync(user, HttpMethod.Put, route, profile, userCsrf, version))
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using (var foreignWrite = await WriteVehicleAsync(admin, HttpMethod.Put, route, profile, adminCsrf, updated.Headers.ETag.Tag))
            Assert.Equal(HttpStatusCode.NotFound, foreignWrite.StatusCode);
        saved = (await user.GetFromJsonAsync<JsonElement>(route, CancellationToken)).GetProperty("profile");
        Assert.Equal("Experimental", saved.GetProperty("otherTransmissionDescription").GetString());
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("powerKw").ValueKind);
    }

    [Fact]
    public async Task CaptureRollsBackVehicleHistoryAndPlateOnConflictsAndReusesExplicitVehicle()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock());
        using var user = CreateBrowserClient(host);
        using var admin = CreateBrowserClient(host);
        using var userLogin = await LoginAsync(user, "basic");
        using var adminLogin = await LoginAsync(admin, "administrator");
        var csrf = (await user.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        var adminCsrf = (await admin.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        const string route = "/api/v1/vehicles/capture";
        var profile = new { manufacturerName = "Example", modelName = "Fixture" };
        var owned = new { status = "Current", type = "Ownership", from = new { year = 2020, month = 1, day = 1 } };
        var firstPlate = new { countryCode = "DE", displayValue = "ZZ-FX 42" };
        var assignment = new { plate = firstPlate, validFrom = new { year = 2020, month = 1, day = 1 }, isPrimary = true };
        using var created = await WriteVehicleAsync(user, HttpMethod.Post, route, new { newVehicle = profile, ownership = owned, assignment }, csrf);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var first = await created.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var firstId = first.GetProperty("vehicleId").GetGuid();
        Assert.NotEqual(Guid.Empty, first.GetProperty("ownershipPeriodId").GetGuid());
        Assert.NotEqual(Guid.Empty, first.GetProperty("plateAssignmentId").GetGuid());
        using (var conflict = await WriteVehicleAsync(user, HttpMethod.Post, route, new { newVehicle = profile, ownership = owned, assignment }, csrf))
            Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        var invalidAssignment = new
        {
            plate = new { countryCode = "DE", displayValue = "ZZ-FX 43" }, validFrom = new { year = 2020, month = 2, day = 1 },
            validUntil = new { year = 2020, month = 1, day = 1 },
        };
        using (var invalid = await WriteVehicleAsync(user, HttpMethod.Post, route,
            new { newVehicle = profile, driving = new { }, assignment = invalidAssignment }, csrf))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using (var missing = await WriteVehicleAsync(user, HttpMethod.Post, route,
            new { newVehicle = profile, driving = new { }, observation = new { existingId = Guid.CreateVersion7() } }, csrf))
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            Assert.Equal(1, await db.Vehicles.CountAsync(CancellationToken));
            Assert.Equal(1, await db.OwnershipPeriods.CountAsync(CancellationToken));
            Assert.Equal(1, await db.PlateAssignments.CountAsync(CancellationToken));
            Assert.Equal(1, await db.LicensePlates.CountAsync(CancellationToken));
            Assert.Empty(await db.DrivingEvents.ToArrayAsync(CancellationToken));
        }
        using (var foreign = await WriteVehicleAsync(admin, HttpMethod.Post, route,
            new { existingVehicleId = firstId, driving = new { } }, adminCsrf))
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        using var driven = await WriteVehicleAsync(user, HttpMethod.Post, route,
            new { existingVehicleId = firstId, driving = new { date = new { year = 2021, month = 2, day = 1 } }, observation = firstPlate }, csrf);
        Assert.Equal(HttpStatusCode.Created, driven.StatusCode);
        var driving = await driven.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        Assert.Equal(firstId, driving.GetProperty("vehicleId").GetGuid());
        Assert.NotEqual(Guid.Empty, driving.GetProperty("drivingEventId").GetGuid());
        Assert.NotEqual(Guid.Empty, driving.GetProperty("plateObservationId").GetGuid());
        using (var minimal = await WriteVehicleAsync(user, HttpMethod.Post, route, new { newVehicle = profile, driving = new { } }, csrf))
            Assert.Equal(HttpStatusCode.Created, minimal.StatusCode);
        await using var finalScope = host.Services.CreateAsyncScope();
        var finalDb = finalScope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        Assert.Equal(2, await finalDb.Vehicles.CountAsync(CancellationToken));
        Assert.Equal(2, await finalDb.DrivingEvents.CountAsync(CancellationToken));
        Assert.Equal(1, await finalDb.PlateObservations.CountAsync(CancellationToken));
        Assert.Equal(1, await finalDb.LicensePlates.CountAsync(CancellationToken));
    }

    [Fact]
    public async Task GarageAndTimelineRetainOwnershipStatusPartialDatesAndAccountIsolation()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock());
        using var user = CreateBrowserClient(host);
        using var admin = CreateBrowserClient(host);
        using var userLogin = await LoginAsync(user, "basic");
        using var adminLogin = await LoginAsync(admin, "administrator");
        var csrf = (await user.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        const string capture = "/api/v1/vehicles/capture";
        var profile = new { manufacturerName = "Example", modelName = "Fixture" };
        using var newCurrent = await WriteVehicleAsync(user, HttpMethod.Post, capture, new
        {
            newVehicle = profile, ownership = new { status = "Ended", type = "Leasing", from = new { year = 2020, month = 1, day = 1 }, until = new { year = 2021, month = 1, day = 1 } },
            assignment = new { plate = new { countryCode = "DE", displayValue = "ZZ-FX 44" }, validFrom = new { year = 2020, month = 1, day = 1 }, isPrimary = true },
        }, csrf);
        Assert.Equal(HttpStatusCode.Created, newCurrent.StatusCode);
        var current = await newCurrent.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var currentId = current.GetProperty("vehicleId").GetGuid();
        var earlier = current.GetProperty("ownershipPeriodId").GetGuid();
        using var change = await WriteVehicleAsync(user, HttpMethod.Post, capture, new
        {
            existingVehicleId = currentId,
            ownership = new { status = "Current", type = "Ownership", from = new { year = 2021, month = 1, day = 1 }, confirmTransitionFromPeriodId = earlier },
        }, csrf);
        Assert.Equal(HttpStatusCode.Created, change.StatusCode);
        using var former = await WriteVehicleAsync(user, HttpMethod.Post, capture,
            new { newVehicle = profile, ownership = new { status = "Ended" } }, csrf);
        Assert.Equal(HttpStatusCode.Created, former.StatusCode);
        var formerId = (await former.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("vehicleId").GetGuid();
        using var trip = await WriteVehicleAsync(user, HttpMethod.Post, capture,
            new { existingVehicleId = currentId, driving = new { date = new { year = 2022, month = 6 }, usageType = "RentalCar", manualDistanceKm = 0 } }, csrf);
        Assert.Equal(HttpStatusCode.Created, trip.StatusCode);
        using var unknown = await WriteVehicleAsync(user, HttpMethod.Post, capture, new { existingVehicleId = formerId, driving = new { } }, csrf);
        Assert.Equal(HttpStatusCode.Created, unknown.StatusCode);
        var garage = await user.GetFromJsonAsync<JsonElement>("/api/v1/garage?current=true&type=Ownership", CancellationToken);
        Assert.Equal(1, garage.GetProperty("total").GetInt64());
        var vehicle = garage.GetProperty("vehicles")[0];
        Assert.Equal(currentId, vehicle.GetProperty("id").GetGuid());
        Assert.Equal("ZZ-FX 44", vehicle.GetProperty("plate").GetProperty("displayValue").GetString());
        Assert.Equal(2, vehicle.GetProperty("periods").GetArrayLength());
        Assert.Equal("Ownership", vehicle.GetProperty("periods")[0].GetProperty("type").GetString());
        var oldType = await user.GetFromJsonAsync<JsonElement>("/api/v1/garage?current=true&type=Leasing", CancellationToken);
        Assert.Equal(0, oldType.GetProperty("total").GetInt64());
        var formerGarage = await user.GetFromJsonAsync<JsonElement>("/api/v1/garage?current=false", CancellationToken);
        Assert.Equal(1, formerGarage.GetProperty("total").GetInt64());
        Assert.Equal(formerId, formerGarage.GetProperty("vehicles")[0].GetProperty("id").GetGuid());
        var list = await user.GetFromJsonAsync<JsonElement>("/api/v1/vehicles", CancellationToken);
        Assert.Equal("ZZ-FX 44", list.GetProperty("vehicles").EnumerateArray().Single(row => row.GetProperty("id").GetGuid() == currentId)
            .GetProperty("plate").GetProperty("displayValue").GetString());
        var timeline = await user.GetFromJsonAsync<JsonElement>("/api/v1/history?dated=true", CancellationToken);
        Assert.Equal(3, timeline.GetProperty("total").GetInt64());
        var latest = timeline.GetProperty("entries")[0];
        Assert.Equal("driving", latest.GetProperty("kind").GetString());
        Assert.Equal(6, latest.GetProperty("start").GetProperty("month").GetInt32());
        Assert.Equal(JsonValueKind.Null, latest.GetProperty("start").GetProperty("day").ValueKind);
        Assert.Equal(0m, latest.GetProperty("distanceKm").GetDecimal());
        Assert.Equal("ZZ-FX 44", latest.GetProperty("plate").GetProperty("displayValue").GetString());
        var currentOwnership = timeline.GetProperty("entries").EnumerateArray().Single(row =>
            row.GetProperty("kind").GetString() == "ownership" && row.GetProperty("ownershipStatus").GetString() == "Current");
        Assert.Equal("ZZ-FX 44", currentOwnership.GetProperty("plate").GetProperty("displayValue").GetString());
        var undated = await user.GetFromJsonAsync<JsonElement>("/api/v1/history?dated=false", CancellationToken);
        Assert.Equal(2, undated.GetProperty("total").GetInt64());
        Assert.All(undated.GetProperty("entries").EnumerateArray(), row => Assert.Equal(JsonValueKind.Null, row.GetProperty("start").ValueKind));
        var filtered = await user.GetFromJsonAsync<JsonElement>("/api/v1/history?usageType=RentalCar", CancellationToken);
        Assert.Equal(1, filtered.GetProperty("total").GetInt64());
        Assert.Equal(0, (await admin.GetFromJsonAsync<JsonElement>("/api/v1/garage", CancellationToken)).GetProperty("total").GetInt64());
        Assert.Equal(0, (await admin.GetFromJsonAsync<JsonElement>("/api/v1/history", CancellationToken)).GetProperty("total").GetInt64());
    }

    [Fact]
    public async Task RecycleBinGroupsOnlyActiveChildrenAndRejectsChangedPreview()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock());
        using var user = CreateBrowserClient(host);
        using var admin = CreateBrowserClient(host);
        using var userLogin = await LoginAsync(user, "basic");
        using var adminLogin = await LoginAsync(admin, "administrator");
        var csrf = (await user.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        const string capture = "/api/v1/vehicles/capture";
        var profile = new { manufacturerName = "Example", modelName = "Fixture", vin = "FIKTIV 123", confirmHistoricalVin = true };
        var plate = new { countryCode = "DE", displayValue = "ZZ-FX 46" };
        var assignment = new { plate, validFrom = new { year = 2020, month = 1, day = 1 } };
        var ownership = new { status = "Current", type = "Ownership" };
        using var created = await WriteVehicleAsync(user, HttpMethod.Post, capture, new { newVehicle = profile, ownership, assignment }, csrf);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("vehicleId").GetGuid();
        var route = $"/api/v1/vehicles/{id}";
        using var firstTrip = await WriteVehicleAsync(user, HttpMethod.Post, capture, new { existingVehicleId = id, driving = new { }, observation = plate }, csrf);
        Assert.Equal(HttpStatusCode.Created, firstTrip.StatusCode);
        var trip = await firstTrip.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var eventId = trip.GetProperty("drivingEventId").GetGuid();
        var observationId = trip.GetProperty("plateObservationId").GetGuid();
        using var observedPreview = await user.GetAsync($"{route}/deletion-preview?kind=PlateObservation&id={observationId}", CancellationToken);
        Assert.Equal(HttpStatusCode.OK, observedPreview.StatusCode);
        using (var wrongParent = await WriteVehicleAsync(user, HttpMethod.Delete, $"{route}/driving-events/{Guid.CreateVersion7()}/plate-observations/{observationId}",
            new { }, csrf, observedPreview.Headers.ETag!.Tag))
            Assert.Equal(HttpStatusCode.NotFound, wrongParent.StatusCode);
        using var eventPreview = await user.GetAsync($"{route}/deletion-preview?kind=DrivingEvent&id={eventId}", CancellationToken);
        Assert.Equal(HttpStatusCode.OK, eventPreview.StatusCode);
        var eventCounts = (await eventPreview.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("counts");
        Assert.Equal(1, eventCounts.GetProperty("drivingEvents").GetInt32());
        Assert.Equal(1, eventCounts.GetProperty("plateObservations").GetInt32());
        using (var delete = await WriteVehicleAsync(user, HttpMethod.Delete, $"{route}/driving-events/{eventId}", new { }, csrf, eventPreview.Headers.ETag!.Tag))
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        var bin = await user.GetFromJsonAsync<JsonElement>("/api/v1/recycle-bin", CancellationToken);
        Assert.Equal(1, bin.GetProperty("total").GetInt64());
        var independent = bin.GetProperty("entries")[0];
        Assert.Equal(eventId, independent.GetProperty("id").GetGuid());
        var operation = independent.GetProperty("operationId").GetGuid();
        var deletedAt = independent.GetProperty("deletedAt").GetDateTimeOffset();
        Assert.Equal(deletedAt.AddDays(30), independent.GetProperty("expiresAt").GetDateTimeOffset());
        using var oldPreview = await user.GetAsync($"{route}/deletion-preview", CancellationToken);
        Assert.Equal(HttpStatusCode.OK, oldPreview.StatusCode);
        using var secondTrip = await WriteVehicleAsync(user, HttpMethod.Post, capture, new { existingVehicleId = id, driving = new { } }, csrf);
        Assert.Equal(HttpStatusCode.Created, secondTrip.StatusCode);
        using var details = await WriteVehicleAsync(user, HttpMethod.Post, $"{route}/technical-details", new { powerKw = 120 }, csrf);
        Assert.Equal(HttpStatusCode.Created, details.StatusCode);
        using (var stale = await WriteVehicleAsync(user, HttpMethod.Delete, route, new { }, csrf, oldPreview.Headers.ETag!.Tag))
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using (var foreign = await admin.GetAsync($"{route}/deletion-preview", CancellationToken))
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        using var preview = await user.GetAsync($"{route}/deletion-preview", CancellationToken);
        var counts = (await preview.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("counts");
        Assert.Equal(1, counts.GetProperty("drivingEvents").GetInt32());
        Assert.Equal(1, counts.GetProperty("ownershipPeriods").GetInt32());
        Assert.Equal(1, counts.GetProperty("plateAssignments").GetInt32());
        Assert.Equal(0, counts.GetProperty("plateObservations").GetInt32());
        Assert.Equal(1, counts.GetProperty("technicalProfiles").GetInt32());
        using (var deleted = await WriteVehicleAsync(user, HttpMethod.Delete, route, new { }, csrf, preview.Headers.ETag!.Tag))
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        bin = await user.GetFromJsonAsync<JsonElement>("/api/v1/recycle-bin", CancellationToken);
        Assert.Equal(2, bin.GetProperty("total").GetInt64());
        independent = bin.GetProperty("entries").EnumerateArray().Single(row => row.GetProperty("id").GetGuid() == eventId);
        Assert.Equal(operation, independent.GetProperty("operationId").GetGuid());
        Assert.Equal(deletedAt, independent.GetProperty("deletedAt").GetDateTimeOffset());
        Assert.Equal(id, independent.GetProperty("blockedById").GetGuid());
        var root = bin.GetProperty("entries").EnumerateArray().Single(row => row.GetProperty("id").GetGuid() == id);
        Assert.NotEqual(operation, root.GetProperty("operationId").GetGuid());
        Assert.Equal(0, (await user.GetFromJsonAsync<JsonElement>("/api/v1/garage", CancellationToken)).GetProperty("total").GetInt64());
        Assert.Equal(0, (await user.GetFromJsonAsync<JsonElement>("/api/v1/history", CancellationToken)).GetProperty("total").GetInt64());
        Assert.Equal(0, (await admin.GetFromJsonAsync<JsonElement>("/api/v1/recycle-bin", CancellationToken)).GetProperty("total").GetInt64());
        using (var search = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/search", new { text = "FIKTIV 123" }, csrf))
            Assert.Equal(0, (await search.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("private").GetProperty("total").GetInt64());
        using (var technical = await user.GetAsync($"{route}/technical-details", CancellationToken))
            Assert.Equal(HttpStatusCode.NotFound, technical.StatusCode);
        using var reused = await WriteVehicleAsync(user, HttpMethod.Post, capture, new { newVehicle = profile, ownership, assignment }, csrf);
        Assert.Equal(HttpStatusCode.Created, reused.StatusCode);
        var rootRoute = $"/api/v1/recycle-bin/{id}/Vehicle/{id}";
        var eventRoute = $"/api/v1/recycle-bin/{id}/DrivingEvent/{eventId}";
        using var rootDetails = await user.GetAsync(rootRoute, CancellationToken);
        Assert.Equal(HttpStatusCode.OK, rootDetails.StatusCode);
        var rootVersion = rootDetails.Headers.ETag!.Tag;
        var records = (await rootDetails.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("records");
        var assignmentId = records.EnumerateArray().Single(record => record.GetProperty("kind").GetString() == "PlateAssignment").GetProperty("id").GetGuid();
        Assert.DoesNotContain(records.EnumerateArray(), record => record.GetProperty("id").GetGuid() == eventId);
        using (var foreignDetails = await admin.GetAsync(rootRoute, CancellationToken))
            Assert.Equal(HttpStatusCode.NotFound, foreignDetails.StatusCode);
        using var eventDetails = await user.GetAsync(eventRoute, CancellationToken);
        var eventVersion = eventDetails.Headers.ETag!.Tag;
        using (var blocked = await WriteVehicleAsync(user, HttpMethod.Post, eventRoute + "/restore", new { }, csrf, eventVersion))
        {
            Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
            Assert.Equal("restore_parent_first", (await blocked.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("conflicts")[0].GetProperty("code").GetString());
        }
        using (var conflict = await WriteVehicleAsync(user, HttpMethod.Post, rootRoute + "/restore", new { }, csrf, rootVersion))
        {
            Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
            var codes = (await conflict.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("conflicts").EnumerateArray()
                .Select(row => row.GetProperty("code").GetString()).ToArray();
            Assert.Contains("duplicate_vin", codes);
            Assert.Contains("plate_interval_overlap", codes);
        }
        var correctedVin = new { vin = (string?)null };
        using (var partial = await WriteVehicleAsync(user, HttpMethod.Post, rootRoute + "/restore", new { vin = correctedVin }, csrf, rootVersion))
        {
            Assert.Equal(HttpStatusCode.Conflict, partial.StatusCode);
            Assert.Equal("plate_interval_overlap", (await partial.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("conflicts")[0].GetProperty("code").GetString());
        }
        using (var unchanged = await user.GetAsync(rootRoute, CancellationToken))
        {
            Assert.Equal(rootVersion, unchanged.Headers.ETag!.Tag);
            Assert.Equal("FIKTIV123", (await unchanged.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("records")[0].GetProperty("profile").GetProperty("vin").GetString());
        }
        using (var restored = await WriteVehicleAsync(user, HttpMethod.Post, rootRoute + "/restore", new
        {
            vin = correctedVin,
            assignments = new[] { new { id = assignmentId, value = new { plate = new { countryCode = "DE", displayValue = "ZZ-FX 47" }, assignment.validFrom } } },
        }, csrf, rootVersion))
            Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        var restoredVehicle = await user.GetFromJsonAsync<JsonElement>(route, CancellationToken);
        Assert.Equal(JsonValueKind.Null, restoredVehicle.GetProperty("vin").ValueKind);
        var restoredAssignments = await user.GetFromJsonAsync<JsonElement>($"{route}/plate-assignments", CancellationToken);
        Assert.Equal("ZZ-FX 47", restoredAssignments.EnumerateArray().Single().GetProperty("plate").GetProperty("displayValue").GetString());
        bin = await user.GetFromJsonAsync<JsonElement>("/api/v1/recycle-bin", CancellationToken);
        Assert.Equal(1, bin.GetProperty("total").GetInt64());
        Assert.Equal(operation, bin.GetProperty("entries")[0].GetProperty("operationId").GetGuid());
        Assert.Equal(JsonValueKind.Null, bin.GetProperty("entries")[0].GetProperty("blockedById").ValueKind);
        using (var restoredEvent = await WriteVehicleAsync(user, HttpMethod.Post, eventRoute + "/restore", new { }, csrf, eventVersion))
            Assert.Equal(HttpStatusCode.OK, restoredEvent.StatusCode);
        var restoredObservations = await user.GetFromJsonAsync<JsonElement>($"{route}/driving-events/{eventId}/plate-observations", CancellationToken);
        Assert.Equal(observationId, restoredObservations.EnumerateArray().Single().GetProperty("id").GetGuid());
        Assert.Equal(0, (await user.GetFromJsonAsync<JsonElement>("/api/v1/recycle-bin", CancellationToken)).GetProperty("total").GetInt64());
    }

    [Fact]
    public async Task RestorationRetainsConfirmedOwnershipTransitionsAndPreviouslyConfirmedDrivingOverlapWithinGroup()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock());
        using var user = CreateBrowserClient(host);
        using var login = await LoginAsync(user, "basic");
        var csrf = (await user.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        const string capture = "/api/v1/vehicles/capture";
        using var vehicle = await WriteVehicleAsync(user, HttpMethod.Post, capture, new
        {
            newVehicle = new { manufacturerName = "Example", modelName = "Fixture" },
            ownership = new { status = "Ended", type = "Leasing", from = new { year = 2020, month = 1, day = 1 }, until = new { year = 2021, month = 1, day = 1 } },
        }, csrf);
        Assert.Equal(HttpStatusCode.Created, vehicle.StatusCode);
        var created = await vehicle.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var id = created.GetProperty("vehicleId").GetGuid();
        var priorId = created.GetProperty("ownershipPeriodId").GetGuid();
        var route = $"/api/v1/vehicles/{id}";
        using var next = await WriteVehicleAsync(user, HttpMethod.Post, capture, new
        {
            existingVehicleId = id,
            ownership = new { status = "Current", type = "Ownership", from = new { year = 2021, month = 1, day = 1 }, confirmTransitionFromPeriodId = priorId },
        }, csrf);
        Assert.Equal(HttpStatusCode.Created, next.StatusCode);
        var currentId = (await next.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("ownershipPeriodId").GetGuid();
        using var reading = await WriteVehicleAsync(user, HttpMethod.Post, $"{route}/ownership-periods/{priorId}/odometer-readings",
            new { kilometers = 10, kind = "Takeover" }, csrf);
        Assert.Equal(HttpStatusCode.Created, reading.StatusCode);
        var readingId = (await reading.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("reading").GetProperty("id").GetGuid();
        for (var index = 0; index < 2; index++)
        {
            using var drive = await WriteVehicleAsync(user, HttpMethod.Post, capture, new
            {
                existingVehicleId = id, driving = new { date = new { year = 2022, month = 6, day = 1 }, confirmOverlap = index == 1 },
            }, csrf);
            Assert.Equal(HttpStatusCode.Created, drive.StatusCode);
        }
        using var preview = await user.GetAsync($"{route}/deletion-preview", CancellationToken);
        using (var deleted = await WriteVehicleAsync(user, HttpMethod.Delete, route, new { }, csrf, preview.Headers.ETag!.Tag))
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        var recycle = $"/api/v1/recycle-bin/{id}/Vehicle/{id}";
        using var details = await user.GetAsync(recycle, CancellationToken);
        using (var restore = await WriteVehicleAsync(user, HttpMethod.Post, recycle + "/restore", new { }, csrf, details.Headers.ETag!.Tag))
            Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
        var current = await user.GetFromJsonAsync<JsonElement>($"{route}/ownership-periods/{currentId}", CancellationToken);
        Assert.Equal(priorId, current.GetProperty("transitionFromPeriodId").GetGuid());
        Assert.Equal("Current", current.GetProperty("status").GetString());
        var prior = await user.GetFromJsonAsync<JsonElement>($"{route}/ownership-periods/{priorId}", CancellationToken);
        Assert.Equal(readingId, prior.GetProperty("readings")[0].GetProperty("id").GetGuid());
        Assert.Equal(2, (await user.GetFromJsonAsync<JsonElement>($"{route}/driving-events", CancellationToken)).GetProperty("total").GetInt64());
    }

    [Fact]
    public async Task PermanentDeletionRequiresConfirmationAndPreservesSharedPlateAndSuccessor()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock());
        using var user = CreateBrowserClient(host);
        using var admin = CreateBrowserClient(host);
        using var userLogin = await LoginAsync(user, "basic");
        using var adminLogin = await LoginAsync(admin, "administrator");
        var csrf = (await user.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        var adminCsrf = (await admin.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        const string capture = "/api/v1/vehicles/capture";
        var profile = new { manufacturerName = "Example", modelName = "Fixture" };
        var plate = new { countryCode = "DE", displayValue = "ZZ-FX 48" };
        var transition = new { year = 2021, month = 1, day = 1 };
        using var first = await WriteVehicleAsync(user, HttpMethod.Post, capture, new
        {
            newVehicle = profile, driving = new { }, assignment = new { plate, validFrom = new { year = 2020, month = 1, day = 1 }, validUntil = transition },
        }, csrf);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var firstResult = await first.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var firstId = firstResult.GetProperty("vehicleId").GetGuid();
        var earlierAssignment = firstResult.GetProperty("plateAssignmentId").GetGuid();
        var firstRoute = $"/api/v1/vehicles/{firstId}";
        using var second = await WriteVehicleAsync(user, HttpMethod.Post, capture, new
        {
            newVehicle = profile, driving = new { }, assignment = new { plate, validFrom = transition, confirmTransitionFromAssignmentId = earlierAssignment },
        }, csrf);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var secondId = (await second.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("vehicleId").GetGuid();
        using var orphan = await WriteVehicleAsync(user, HttpMethod.Post, firstRoute + "/plate-assignments", new
        {
            plate = new { countryCode = "DE", displayValue = "ZZ-FX 49" }, validFrom = new { year = 2020, month = 1, day = 1 },
        }, csrf);
        Assert.Equal(HttpStatusCode.Created, orphan.StatusCode);
        using var technical = await WriteVehicleAsync(user, HttpMethod.Post, firstRoute + "/technical-details", new { powerKw = 120 }, csrf);
        Assert.Equal(HttpStatusCode.Created, technical.StatusCode);
        var eventId = firstResult.GetProperty("drivingEventId").GetGuid();
        using var eventPreview = await user.GetAsync($"{firstRoute}/deletion-preview?kind=DrivingEvent&id={eventId}", CancellationToken);
        using (var deletedEvent = await WriteVehicleAsync(user, HttpMethod.Delete, $"{firstRoute}/driving-events/{eventId}", new { }, csrf, eventPreview.Headers.ETag!.Tag))
            Assert.Equal(HttpStatusCode.NoContent, deletedEvent.StatusCode);
        using var preview = await user.GetAsync(firstRoute + "/deletion-preview", CancellationToken);
        using (var deleted = await WriteVehicleAsync(user, HttpMethod.Delete, firstRoute, new { }, csrf, preview.Headers.ETag!.Tag))
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        var recycle = $"/api/v1/recycle-bin/{firstId}/Vehicle/{firstId}";
        using var purgePreview = await user.GetAsync(recycle + "/purge-preview", CancellationToken);
        Assert.Equal(HttpStatusCode.OK, purgePreview.StatusCode);
        var counts = (await purgePreview.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("counts");
        Assert.Equal(1, counts.GetProperty("drivingEvents").GetInt32());
        Assert.Equal(2, counts.GetProperty("plateAssignments").GetInt32());
        Assert.Equal(1, counts.GetProperty("technicalProfiles").GetInt32());
        var version = purgePreview.Headers.ETag!.Tag;
        using (var noConfirmation = await WriteVehicleAsync(user, HttpMethod.Post, recycle + "/purge", new { confirmPermanentDeletion = false }, csrf, version))
            Assert.Equal(HttpStatusCode.BadRequest, noConfirmation.StatusCode);
        using (var foreign = await WriteVehicleAsync(admin, HttpMethod.Post, recycle + "/purge", new { confirmPermanentDeletion = true }, adminCsrf, version))
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        using (var removed = await WriteVehicleAsync(user, HttpMethod.Post, recycle + "/purge", new { confirmPermanentDeletion = true }, csrf, version))
            Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        using (var gone = await user.GetAsync(recycle, CancellationToken))
            Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        Assert.Equal(secondId, (await db.Vehicles.SingleAsync(CancellationToken)).Id);
        Assert.Empty(await db.VehicleTechnicalDetails.ToArrayAsync(CancellationToken));
        Assert.Equal(secondId, (await db.DrivingEvents.SingleAsync(CancellationToken)).VehicleId);
        var remaining = await db.PlateAssignments.SingleAsync(CancellationToken);
        Assert.Equal(secondId, remaining.VehicleId);
        Assert.Null(remaining.TransitionFromAssignmentId);
        Assert.Equal("ZZ-FX 48", (await db.LicensePlates.SingleAsync(CancellationToken)).DisplayValue);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(10)]
    public async Task StartupCleanupExpiresIndependentChildrenAndGroupsAtRetentionBoundary(int retentionDays)
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        WebApplicationFactory<Program> CreateRetentionHost() => retentionDays == 30 ? CreateHost(connectionString, clock) :
            CreateHost(connectionString, clock).WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["RecycleBin:RetentionDays"] = retentionDays.ToString(System.Globalization.CultureInfo.InvariantCulture) })));
        var now = clock.GetUtcNow();
        Guid oldRootId, retainedRootId, retainedChildId, activeRootId, nonExpiredId;
        await using (var setup = CreateRetentionHost())
        {
            using var client = setup.CreateClient();
            await using var scope = setup.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            var born = now.AddDays(-50);
            var user = CarTrack.Domain.Users.CarTrackUser.Create("https://example.invalid/fixture", "retention-fixture", null, born);
            var profile = new CarTrack.Domain.Vehicles.VehicleProfile { ManufacturerName = "Example", ModelName = "Fixture" };
            var old = CarTrack.Domain.Vehicles.Vehicle.Create(user.Id, profile, born);
            var oldEvent = CarTrack.Domain.History.DrivingEvent.Create(user.Id, old.Id, new(), born);
            var oldGroup = Guid.CreateVersion7();
            old.Delete(oldGroup, now.AddDays(-retentionDays));
            oldEvent.Delete(oldGroup, now.AddDays(-retentionDays));
            oldRootId = old.Id;
            var retained = CarTrack.Domain.Vehicles.Vehicle.Create(user.Id, profile, born);
            retainedRootId = retained.Id;
            var early = CarTrack.Domain.History.DrivingEvent.Create(user.Id, retained.Id, new(), born);
            early.Delete(Guid.CreateVersion7(), now.AddDays(-retentionDays - 1));
            var retainedChild = CarTrack.Domain.History.DrivingEvent.Create(user.Id, retained.Id, new(), born);
            retainedChildId = retainedChild.Id;
            var recentGroup = Guid.CreateVersion7();
            retained.Delete(recentGroup, now.AddDays(-5));
            retainedChild.Delete(recentGroup, now.AddDays(-5));
            var active = CarTrack.Domain.Vehicles.Vehicle.Create(user.Id, profile, born);
            activeRootId = active.Id;
            var expired = CarTrack.Domain.History.DrivingEvent.Create(user.Id, active.Id, new(), born);
            expired.Delete(Guid.CreateVersion7(), now.AddDays(-retentionDays));
            var notExpired = CarTrack.Domain.History.DrivingEvent.Create(user.Id, active.Id, new(), born);
            nonExpiredId = notExpired.Id;
            notExpired.Delete(Guid.CreateVersion7(), now.AddDays(-retentionDays + 1));
            db.AddRange(user, old, oldEvent, retained, early, retainedChild, active, expired, notExpired);
            await db.SaveChangesAsync(CancellationToken);
            var purge = scope.ServiceProvider.GetRequiredService<CarTrack.Application.RecycleBin.IRecyclePurgeStore>();
            Assert.Equal(3, (await purge.ReadExpiredAsync(now.AddDays(-retentionDays), 100, CancellationToken)).Count);
        }
        await using var first = CreateRetentionHost();
        await using var second = CreateRetentionHost();
        using var firstClient = first.CreateClient();
        using var secondClient = second.CreateClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        while (true)
        {
            await using var scope = second.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            var vehicles = await db.Vehicles.AsNoTracking().ToArrayAsync(timeout.Token);
            var events = await db.DrivingEvents.AsNoTracking().ToArrayAsync(timeout.Token);
            if (vehicles.Length == 2 && events.Length == 2)
            {
                Assert.DoesNotContain(vehicles, row => row.Id == oldRootId);
                Assert.Contains(vehicles, row => row.Id == retainedRootId && row.DeletedAt.HasValue);
                Assert.Contains(vehicles, row => row.Id == activeRootId && row.DeletedAt is null);
                Assert.Contains(events, row => row.Id == retainedChildId);
                Assert.Contains(events, row => row.Id == nonExpiredId);
                break;
            }
            await Task.Delay(TimeSpan.FromMilliseconds(100), timeout.Token);
        }
    }

    [Fact]
    public async Task StatisticsKeepPersonalDistanceAndOwnershipMileageSeparateAndApplyFiltersPrivately()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock());
        using var user = CreateBrowserClient(host);
        using var admin = CreateBrowserClient(host);
        using var userLogin = await LoginAsync(user, "basic");
        using var adminLogin = await LoginAsync(admin, "administrator");
        var csrf = (await user.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        var adminCsrf = (await admin.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        const string capture = "/api/v1/vehicles/capture";
        using var vehicle = await WriteVehicleAsync(user, HttpMethod.Post, capture, new
        {
            newVehicle = new { manufacturerName = "Example", modelName = "Owned", vehicleType = "Passenger Vehicle", buildYear = 2020, modelYear = 2021 },
            ownership = new { status = "Current", type = "Ownership", from = new { year = 2022, month = 1, day = 1 } },
        }, csrf);
        Assert.Equal(HttpStatusCode.Created, vehicle.StatusCode);
        var data = await vehicle.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var id = data.GetProperty("vehicleId").GetGuid();
        var periodId = data.GetProperty("ownershipPeriodId").GetGuid();
        var route = $"/api/v1/vehicles/{id}";
        foreach (var reading in new[]
        {
            new { kilometers = 20000, kind = "Takeover", date = new { year = 2022, month = 1, day = 1 } },
            new { kilometers = 50000, kind = "Intermediate", date = new { year = 2024, month = 1, day = 1 } },
        })
        {
            using var response = await WriteVehicleAsync(user, HttpMethod.Post, $"{route}/ownership-periods/{periodId}/odometer-readings", reading, csrf);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }
        using var technical = await WriteVehicleAsync(user, HttpMethod.Post, route + "/technical-details", new
        {
            powerKw = 120, topSpeedKmh = 200, powertrainType = "plugInHybrid", energySources = new[] { "gasoline", "electricity" },
        }, csrf);
        Assert.Equal(HttpStatusCode.Created, technical.StatusCode);
        using var trip = await WriteVehicleAsync(user, HttpMethod.Post, capture, new
        {
            existingVehicleId = id, driving = new { date = new { year = 2022, month = 12, day = 31 }, endDate = new { year = 2023, month = 1, day = 1 }, manualDistanceKm = 100, usageType = "OwnVehicle" },
        }, csrf);
        Assert.Equal(HttpStatusCode.Created, trip.StatusCode);
        using var undated = await WriteVehicleAsync(user, HttpMethod.Post, capture, new { existingVehicleId = id, driving = new { manualDistanceKm = 80 } }, csrf);
        Assert.Equal(HttpStatusCode.Created, undated.StatusCode);
        using var rental = await WriteVehicleAsync(user, HttpMethod.Post, capture, new
        {
            newVehicle = new { manufacturerName = "Different", modelName = "Rental", vehicleType = "Truck" },
            driving = new { date = new { year = 2023, month = 6, day = 1 }, manualDistanceKm = 200, usageType = "RentalCar" },
        }, csrf);
        Assert.Equal(HttpStatusCode.Created, rental.StatusCode);
        var rentalId = (await rental.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("vehicleId").GetGuid();
        using var foreign = await WriteVehicleAsync(admin, HttpMethod.Post, capture, new
        {
            newVehicle = new { manufacturerName = "Foreign", modelName = "Fixture" }, driving = new { manualDistanceKm = 9000 },
        }, adminCsrf);
        Assert.Equal(HttpStatusCode.Created, foreign.StatusCode);
        var all = await user.GetFromJsonAsync<JsonElement>("/api/v1/statistics", CancellationToken);
        var totals = all.GetProperty("totals");
        Assert.Equal(2, totals.GetProperty("drivenVehicles").GetInt32());
        Assert.Equal(3, totals.GetProperty("drivingEvents").GetInt32());
        Assert.Equal(1, totals.GetProperty("currentVehicles").GetInt32());
        Assert.Equal(380m, totals.GetProperty("personalDistanceKm").GetDecimal());
        Assert.Equal(30000m, totals.GetProperty("ownershipMileageKm").GetDecimal());
        Assert.False(totals.GetProperty("personalDistanceEstimated").GetBoolean());
        var years = all.GetProperty("years").EnumerateArray().ToArray();
        var year2022 = years.Single(year => year.GetProperty("year").GetInt32() == 2022);
        Assert.Equal(50m, year2022.GetProperty("personalDistanceKm").GetDecimal());
        Assert.Equal(15000m, year2022.GetProperty("ownershipMileageKm").GetDecimal());
        Assert.True(year2022.GetProperty("personalDistanceEstimated").GetBoolean());
        Assert.True(year2022.GetProperty("ownershipMileageEstimated").GetBoolean());
        Assert.Equal(JsonValueKind.Null, years.Single(year => year.GetProperty("year").GetInt32() == 2024).GetProperty("ownershipMileageKm").ValueKind);
        var records = all.GetProperty("records");
        Assert.Equal(id, records.GetProperty("mostPowerful").GetProperty("vehicle").GetProperty("id").GetGuid());
        Assert.Equal(2020m, records.GetProperty("oldest").GetProperty("value").GetDecimal());
        Assert.Equal(rentalId, records.GetProperty("highestPersonalDistance").GetProperty("vehicle").GetProperty("id").GetGuid());
        Assert.Equal(3, all.GetProperty("distributions").GetProperty("energySources").GetArrayLength());
        using var filtered = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/statistics/query", new { fromYear = 2022, untilYear = 2022 }, csrf);
        Assert.Equal(HttpStatusCode.OK, filtered.StatusCode);
        var filteredTotals = (await filtered.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("totals");
        Assert.Equal(1, filteredTotals.GetProperty("drivingEvents").GetInt32());
        Assert.Equal(50m, filteredTotals.GetProperty("personalDistanceKm").GetDecimal());
        Assert.Equal(15000m, filteredTotals.GetProperty("ownershipMileageKm").GetDecimal());
        using var usage = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/statistics/query", new { usageType = "RentalCar" }, csrf);
        var usageTotals = (await usage.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("totals");
        Assert.Equal(1, usageTotals.GetProperty("drivenVehicles").GetInt32());
        Assert.Equal(200m, usageTotals.GetProperty("personalDistanceKm").GetDecimal());
        Assert.Equal(30000m, usageTotals.GetProperty("ownershipMileageKm").GetDecimal());
        using var owned = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/statistics/query", new { ownershipScope = "Owned" }, csrf);
        Assert.Equal(180m, (await owned.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("totals").GetProperty("personalDistanceKm").GetDecimal());
        var foreignStats = (await admin.GetFromJsonAsync<JsonElement>("/api/v1/statistics", CancellationToken)).GetProperty("totals");
        Assert.Equal(1, foreignStats.GetProperty("drivenVehicles").GetInt32());
        Assert.Equal(9000m, foreignStats.GetProperty("personalDistanceKm").GetDecimal());
        Assert.Equal(JsonValueKind.Null, foreignStats.GetProperty("ownershipMileageKm").ValueKind);
        var tripId = (await trip.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("drivingEventId").GetGuid();
        using var preview = await user.GetAsync($"{route}/deletion-preview?kind=DrivingEvent&id={tripId}", CancellationToken);
        using (var deleted = await WriteVehicleAsync(user, HttpMethod.Delete, $"{route}/driving-events/{tripId}", new { }, csrf, preview.Headers.ETag!.Tag))
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        var remaining = (await user.GetFromJsonAsync<JsonElement>("/api/v1/statistics", CancellationToken)).GetProperty("totals");
        Assert.Equal(280m, remaining.GetProperty("personalDistanceKm").GetDecimal());
    }

    [Fact]
    public async Task ExpectedAccountHeaderPreventsStaleBrowserStateFromAccessingAnotherAccount()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        await using var host = CreateHost(connectionString, clock);
        using var user = CreateBrowserClient(host);
        using var other = CreateBrowserClient(host);
        using var login = await LoginAsync(user, "basic");
        using var otherLogin = await LoginAsync(other, "administrator");
        var me = await GetMeAsync(user);
        var otherMe = await GetMeAsync(other);
        var id = me.GetProperty("id").GetGuid();
        var otherId = otherMe.GetProperty("id").GetGuid();
        Assert.NotEqual(id, otherId);
        Assert.Equal(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin")).DateTime).ToString("yyyy-MM-dd"),
            me.GetProperty("today").GetString());
        using var stale = new HttpRequestMessage(HttpMethod.Get, "/api/v1/vehicles");
        stale.Headers.Add("X-CarTrack-User", id.ToString("D"));
        using var blocked = await other.SendAsync(stale, CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, blocked.StatusCode);
        Assert.Equal("session_changed", (await blocked.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString());
        using var correct = new HttpRequestMessage(HttpMethod.Get, "/api/v1/vehicles");
        correct.Headers.Add("X-CarTrack-User", otherId.ToString("D"));
        using var accepted = await other.SendAsync(correct, CancellationToken);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }

    private static async Task<HttpResponseMessage> WriteVehicleAsync(HttpClient client, HttpMethod method, string route, object? profile,
        string? csrf, string? version = null)
    {
        using var request = new HttpRequestMessage(method, route) { Content = profile is null ? null : JsonContent.Create(profile) };
        if (csrf is not null)
            request.Headers.Add("X-CSRF-TOKEN", csrf);
        if (version is not null)
            request.Headers.Add("If-Match", version);
        return await client.SendAsync(request, CancellationToken);
    }

    [Fact]
    public async Task DrivingEventsSerializeOverlappingWritesAndProtectDistanceCorrectionsAndOwners()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        await using var host = CreateHost(connectionString, clock);
        await using var secondHost = CreateHost(connectionString, clock);
        using var user = CreateBrowserClient(host);
        using var concurrent = CreateBrowserClient(secondHost);
        using var admin = CreateBrowserClient(host);
        using var login = await LoginAsync(user, "basic");
        using var concurrentLogin = await LoginAsync(concurrent, "basic");
        using var adminLogin = await LoginAsync(admin, "administrator");
        Assert.Equal(HttpStatusCode.Redirect, login.Callback.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, concurrentLogin.Callback.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, adminLogin.Callback.StatusCode);
        var csrf = (await user.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        var concurrentCsrf = (await concurrent.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        var adminCsrf = (await admin.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        using var vehicle = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles",
            new { manufacturerName = "Fiktiver Hersteller", modelName = "Fiktives Modell" }, csrf);
        Assert.Equal(HttpStatusCode.Created, vehicle.StatusCode);
        var vehicleId = (await vehicle.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
        var route = $"/api/v1/vehicles/{vehicleId}/driving-events";
        var date = new { year = 2025, month = 6, day = 15 };
        var profile = new { date, manualDistanceKm = 80m, usageType = "RentalCar" };
        using (var inaccessible = await admin.GetAsync(route, CancellationToken))
            Assert.Equal(HttpStatusCode.NotFound, inaccessible.StatusCode);
        using (var foreignWrite = await WriteVehicleAsync(admin, HttpMethod.Post, route, profile, adminCsrf))
            Assert.Equal(HttpStatusCode.NotFound, foreignWrite.StatusCode);
        using (var invalidCsrf = await WriteVehicleAsync(user, HttpMethod.Post, route, profile, null))
            Assert.Equal(HttpStatusCode.BadRequest, invalidCsrf.StatusCode);
        var results = await Task.WhenAll(WriteVehicleAsync(user, HttpMethod.Post, route, profile, csrf),
            WriteVehicleAsync(concurrent, HttpMethod.Post, route, profile, concurrentCsrf));
        using var created = Assert.Single(results, response => response.StatusCode == HttpStatusCode.Created);
        using var conflict = Assert.Single(results, response => response.StatusCode == HttpStatusCode.Conflict);
        var conflictBody = await conflict.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        Assert.Equal("driving_overlap_confirmation_required", conflictBody.GetProperty("code").GetString());
        var first = await created.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var eventId = first.GetProperty("id").GetGuid();
        Assert.Equal(eventId, conflictBody.GetProperty("conflictingEventIds")[0].GetGuid());
        Assert.Equal(80m, first.GetProperty("distanceKm").GetDecimal());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("startOdometerKm").ValueKind);
        var version = created.Headers.ETag!.Tag;
        var eventRoute = $"{route}/{eventId}";
        using (var confirmed = await WriteVehicleAsync(user, HttpMethod.Post, route, new { date, confirmOverlap = true }, csrf))
        {
            Assert.Equal(HttpStatusCode.Created, confirmed.StatusCode);
            Assert.Equal("overlapping_driving_events", (await confirmed.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("warnings")[0].GetString());
        }
        using (var replacement = await WriteVehicleAsync(user, HttpMethod.Put, eventRoute,
            new { date, startOdometerKm = 100m, endOdometerKm = 180m, confirmOverlap = true }, csrf, version))
        {
            Assert.Equal(HttpStatusCode.Conflict, replacement.StatusCode);
            Assert.Equal("manual_distance_replacement_required", (await replacement.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString());
        }
        using var replaced = await WriteVehicleAsync(user, HttpMethod.Put, eventRoute,
            new { date, startOdometerKm = 100m, endOdometerKm = 180m, confirmOverlap = true, confirmManualReplacement = true }, csrf, version);
        Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
        var calculated = await replaced.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        Assert.Equal(JsonValueKind.Null, calculated.GetProperty("manualDistanceKm").ValueKind);
        Assert.Equal(80m, calculated.GetProperty("distanceKm").GetDecimal());
        using (var stale = await WriteVehicleAsync(user, HttpMethod.Put, eventRoute, profile, csrf, version))
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var incomplete = await WriteVehicleAsync(user, HttpMethod.Put, eventRoute, new { date, startOdometerKm = 100m }, csrf, replaced.Headers.ETag!.Tag);
        Assert.Equal(HttpStatusCode.OK, incomplete.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await incomplete.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("distanceKm").ValueKind);
        using var reversed = await WriteVehicleAsync(user, HttpMethod.Put, eventRoute,
            new { date, startOdometerKm = 100m, endOdometerKm = 50m, manualDistanceKm = 10m }, csrf, incomplete.Headers.ETag!.Tag);
        Assert.Equal(HttpStatusCode.OK, reversed.StatusCode);
        var corrected = await reversed.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        Assert.Equal(10m, corrected.GetProperty("distanceKm").GetDecimal());
        Assert.Contains(corrected.GetProperty("warnings").EnumerateArray(), warning => warning.GetString() == "reversed_odometer");
        using (var undated = await WriteVehicleAsync(user, HttpMethod.Post, route, new { }, csrf))
            Assert.Equal(HttpStatusCode.Created, undated.StatusCode);
        using (var future = await WriteVehicleAsync(user, HttpMethod.Post, route, new { date = new { year = 9999 } }, csrf))
            Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
        var history = await user.GetFromJsonAsync<JsonElement>(route, CancellationToken);
        Assert.Equal(3, history.GetProperty("total").GetInt64());
        Assert.Equal(JsonValueKind.Null, history.GetProperty("events")[2].GetProperty("date").ValueKind);
    }

    [Fact]
    public async Task OwnershipApiConfirmsTypeSwitchAndCalculatesMileageWithinThePrivatePeriod()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock());
        using var user = CreateBrowserClient(host);
        using var admin = CreateBrowserClient(host);
        using var login = await LoginAsync(user, "basic");
        using var adminLogin = await LoginAsync(admin, "administrator");
        Assert.Equal(HttpStatusCode.Redirect, login.Callback.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, adminLogin.Callback.StatusCode);
        var csrf = (await user.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        var adminCsrf = (await admin.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        using var car = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles", new { manufacturerName = "Fiktiv", modelName = "Beispiel" }, csrf);
        Assert.Equal(HttpStatusCode.Created, car.StatusCode);
        var vehicleId = (await car.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
        var baseRoute = $"/api/v1/vehicles/{vehicleId}/ownership-periods";
        using (var inaccessible = await admin.GetAsync(baseRoute, CancellationToken))
            Assert.Equal(HttpStatusCode.NotFound, inaccessible.StatusCode);
        var switchDay = new { year = 2025, month = 6, day = 15 };
        using var lease = await WriteVehicleAsync(user, HttpMethod.Post, baseRoute,
            new { from = new { year = 2020 }, until = switchDay, status = "Current", type = "Leasing" }, csrf);
        Assert.Equal(HttpStatusCode.Created, lease.StatusCode);
        var prior = await lease.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var priorId = prior.GetProperty("id").GetGuid();
        Assert.Equal("Ended", prior.GetProperty("status").GetString());
        using (var requiresConfirmation = await WriteVehicleAsync(user, HttpMethod.Post, baseRoute,
            new { from = switchDay, status = "Current", type = "Ownership" }, csrf))
        {
            Assert.Equal(HttpStatusCode.Conflict, requiresConfirmation.StatusCode);
            Assert.Equal("ownership_transition_confirmation_required", (await requiresConfirmation.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString());
        }
        using var ownership = await WriteVehicleAsync(user, HttpMethod.Post, baseRoute,
            new { from = switchDay, status = "Current", type = "Ownership", confirmTransitionFromPeriodId = priorId }, csrf);
        Assert.Equal(HttpStatusCode.Created, ownership.StatusCode);
        var current = await ownership.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var periodId = current.GetProperty("id").GetGuid();
        var periodRoute = $"{baseRoute}/{periodId}";
        Assert.Equal(priorId, current.GetProperty("transitionFromPeriodId").GetGuid());
        Assert.Equal("Current", current.GetProperty("status").GetString());
        Assert.Equal("Ended", (await user.GetFromJsonAsync<JsonElement>($"{baseRoute}/{priorId}", CancellationToken)).GetProperty("recordedStatus").GetString());
        using (var secondCurrent = await WriteVehicleAsync(user, HttpMethod.Post, baseRoute, new { status = "Current" }, csrf))
        {
            Assert.Equal(HttpStatusCode.Conflict, secondCurrent.StatusCode);
            Assert.Equal("ownership_current_exists", (await secondCurrent.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString());
        }
        var readings = $"{periodRoute}/odometer-readings";
        using (var wrongOwner = await WriteVehicleAsync(admin, HttpMethod.Post, readings, new { kilometers = 10, kind = "Takeover" }, adminCsrf))
            Assert.Equal(HttpStatusCode.NotFound, wrongOwner.StatusCode);
        using (var takeover = await WriteVehicleAsync(user, HttpMethod.Post, readings, new { kilometers = 35000, kind = "Takeover", date = switchDay }, csrf))
            Assert.Equal(HttpStatusCode.Created, takeover.StatusCode);
        using (var duplicate = await WriteVehicleAsync(user, HttpMethod.Post, readings, new { kilometers = 36000, kind = "Takeover" }, csrf))
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var intermediate = await WriteVehicleAsync(user, HttpMethod.Post, readings, new { kilometers = 82500, kind = "Intermediate", date = new { year = 2026, month = 1 } }, csrf);
        Assert.Equal(HttpStatusCode.Created, intermediate.StatusCode);
        var measurement = await intermediate.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        Assert.Equal(47500m, measurement.GetProperty("mileageKm").GetDecimal());
        var details = await user.GetFromJsonAsync<JsonElement>(periodRoute, CancellationToken);
        Assert.Equal(47500m, details.GetProperty("mileageKm").GetDecimal());
        Assert.Equal(2, details.GetProperty("readings").GetArrayLength());
        var readingId = measurement.GetProperty("reading").GetProperty("id").GetGuid();
        using (var inaccessibleReading = await admin.GetAsync($"{readings}/{readingId}", CancellationToken))
            Assert.Equal(HttpStatusCode.NotFound, inaccessibleReading.StatusCode);
    }

    [Fact]
    public async Task ConcurrentConfirmedPlateAssignmentsSerializeAndRequireExplicitSameDayTransfer()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        await using var host = CreateHost(connectionString, clock);
        await using var otherHost = CreateHost(connectionString, clock);
        using var user = CreateBrowserClient(host);
        using var concurrent = CreateBrowserClient(otherHost);
        using var admin = CreateBrowserClient(host);
        using var login = await LoginAsync(user, "basic");
        using var secondLogin = await LoginAsync(concurrent, "basic");
        using var adminLogin = await LoginAsync(admin, "administrator");
        Assert.Equal(HttpStatusCode.Redirect, login.Callback.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, secondLogin.Callback.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, adminLogin.Callback.StatusCode);
        var csrf = (await user.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        var concurrentCsrf = (await concurrent.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        var adminCsrf = (await admin.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        async Task<Guid> CreateVehicleAsync(HttpClient client, string? token, string name)
        {
            using var response = await WriteVehicleAsync(client, HttpMethod.Post, "/api/v1/vehicles", new { manufacturerName = "Fiktiv", modelName = name }, token);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
        }
        var firstVehicle = await CreateVehicleAsync(user, csrf, "A");
        var secondVehicle = await CreateVehicleAsync(user, csrf, "B");
        var adminVehicle = await CreateVehicleAsync(admin, adminCsrf, "C");
        static string Route(Guid vehicle) => $"/api/v1/vehicles/{vehicle}/plate-assignments";
        var number = new { countryCode = "DE", displayValue = "ZZ-ZZ 9999" };
        var initial = new { plate = number, validFrom = new { year = 2020 }, isPrimary = true };
        var outcomes = await Task.WhenAll(WriteVehicleAsync(user, HttpMethod.Post, Route(firstVehicle), initial, csrf),
            WriteVehicleAsync(concurrent, HttpMethod.Post, Route(secondVehicle), initial, concurrentCsrf));
        using var accepted = Assert.Single(outcomes, response => response.StatusCode == HttpStatusCode.Created);
        using var rejected = Assert.Single(outcomes, response => response.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal("plate_interval_overlap", (await rejected.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString());
        var assignment = await accepted.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var firstId = assignment.GetProperty("id").GetGuid();
        var plateId = assignment.GetProperty("plate").GetProperty("id").GetGuid();
        var ownerVehicle = assignment.GetProperty("vehicleId").GetGuid();
        var remainingVehicle = ownerVehicle == firstVehicle ? secondVehicle : firstVehicle;
        var originalRoute = $"{Route(ownerVehicle)}/{firstId}";
        using (var inaccessible = await admin.GetAsync(originalRoute, CancellationToken))
            Assert.Equal(HttpStatusCode.NotFound, inaccessible.StatusCode);
        using (var wrongOwner = await WriteVehicleAsync(admin, HttpMethod.Post, Route(adminVehicle),
            new { plate = new { existingId = plateId }, validFrom = new { year = 2020 } }, adminCsrf))
            Assert.Equal(HttpStatusCode.NotFound, wrongOwner.StatusCode);
        var day = new { year = 2025, month = 6, day = 15 };
        using var ended = await WriteVehicleAsync(user, HttpMethod.Put, originalRoute,
            new { plate = new { existingId = plateId }, validFrom = new { year = 2020 }, validUntil = day, isPrimary = true }, csrf, accepted.Headers.ETag!.Tag);
        Assert.Equal(HttpStatusCode.OK, ended.StatusCode);
        using (var transfer = await WriteVehicleAsync(user, HttpMethod.Post, Route(remainingVehicle),
            new { plate = new { existingId = plateId }, validFrom = day, isPrimary = true }, csrf))
        {
            Assert.Equal(HttpStatusCode.Conflict, transfer.StatusCode);
            Assert.Equal("plate_transition_confirmation_required", (await transfer.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString());
        }
        using var confirmed = await WriteVehicleAsync(user, HttpMethod.Post, Route(remainingVehicle),
            new { plate = new { existingId = plateId }, validFrom = day, isPrimary = true, confirmTransitionFromAssignmentId = firstId }, csrf);
        Assert.Equal(HttpStatusCode.Created, confirmed.StatusCode);
        var current = await confirmed.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        Assert.Equal(firstId, current.GetProperty("transitionFromAssignmentId").GetGuid());
        var currentId = current.GetProperty("id").GetGuid();
        using (var newMain = await WriteVehicleAsync(user, HttpMethod.Post, Route(remainingVehicle),
            new { plate = new { countryCode = "DE", displayValue = "ZZ-Z 999" }, validFrom = day, isPrimary = true }, csrf))
            Assert.Equal(HttpStatusCode.Created, newMain.StatusCode);
        var assigned = await user.GetFromJsonAsync<JsonElement>(Route(remainingVehicle), CancellationToken);
        Assert.Single(assigned.EnumerateArray(), row => row.GetProperty("isPrimary").GetBoolean() && row.GetProperty("isActive").GetBoolean());
        Assert.False(assigned.EnumerateArray().Single(row => row.GetProperty("id").GetGuid() == currentId).GetProperty("isPrimary").GetBoolean());
        using var drive = await WriteVehicleAsync(user, HttpMethod.Post, $"/api/v1/vehicles/{remainingVehicle}/driving-events", new { date = new { year = 2025, month = 7 } }, csrf);
        Assert.Equal(HttpStatusCode.Created, drive.StatusCode);
        var eventId = (await drive.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
        var observations = $"/api/v1/vehicles/{remainingVehicle}/driving-events/{eventId}/plate-observations";
        using var observed = await WriteVehicleAsync(user, HttpMethod.Post, observations, new { existingId = plateId }, csrf);
        Assert.Equal(HttpStatusCode.Created, observed.StatusCode);
        using (var duplicate = await WriteVehicleAsync(user, HttpMethod.Post, observations, new { existingId = plateId }, csrf))
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Single((await user.GetFromJsonAsync<JsonElement>(observations, CancellationToken)).EnumerateArray());
        Assert.Equal(2, (await user.GetFromJsonAsync<JsonElement>(Route(remainingVehicle), CancellationToken)).GetArrayLength());
        using var sharedDayLookup = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles/lookup",
            new { plate = "ZZ-ZZ 9999", countryCode = "DE", date = day }, csrf);
        Assert.Equal(HttpStatusCode.OK, sharedDayLookup.StatusCode);
        var shared = await sharedDayLookup.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        Assert.Equal(2, shared.GetProperty("confirmed").GetArrayLength());
        Assert.All(shared.GetProperty("confirmed").EnumerateArray(), row => Assert.True(row.GetProperty("confirmedTransitionDay").GetBoolean()));
        Assert.Single(shared.GetProperty("observations").EnumerateArray());
        using var later = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles/lookup",
            new { plate = "ZZ-ZZ 9999", countryCode = "DE", date = new { year = 2025, month = 8 } }, csrf);
        var laterResult = await later.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        Assert.Single(laterResult.GetProperty("confirmed").EnumerateArray());
        Assert.Single(laterResult.GetProperty("earlier").EnumerateArray());
        using var undated = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles/lookup", new { plate = "ZZZZ9999", countryCode = "DE" }, csrf);
        var uncertain = await undated.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        Assert.Equal(2, uncertain.GetProperty("undated").GetArrayLength());
        Assert.All(uncertain.GetProperty("undated").EnumerateArray(), row => Assert.False(row.GetProperty("exactPlateIdentity").GetBoolean()));
        using var foreign = await WriteVehicleAsync(admin, HttpMethod.Post, "/api/v1/vehicles/lookup", new { plate = "ZZ-ZZ 9999", countryCode = "DE", date = day }, adminCsrf);
        var foreignResult = await foreign.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        Assert.Empty(foreignResult.GetProperty("confirmed").EnumerateArray());
        Assert.Empty(foreignResult.GetProperty("observations").EnumerateArray());
        // A corrected driving date changes the observation without creating a validity interval.
        using var corrected = await WriteVehicleAsync(user, HttpMethod.Put, $"/api/v1/vehicles/{remainingVehicle}/driving-events/{eventId}",
            new { date = new { year = 2025, month = 9 } }, csrf, drive.Headers.ETag!.Tag);
        Assert.Equal(HttpStatusCode.OK, corrected.StatusCode);
        using var correctedLookup = await WriteVehicleAsync(user, HttpMethod.Post, "/api/v1/vehicles/lookup", new { plate = "ZZ-ZZ 9999", countryCode = "DE" }, csrf);
        var observedDate = (await correctedLookup.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("observations")[0].GetProperty("date");
        Assert.Equal(9, observedDate.GetProperty("month").GetInt32());
    }

    [Fact]
    public async Task PlateCountryPreferenceUsesIsoCodesAndRemainsPersonal()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock());
        using var user = CreateBrowserClient(host);
        using var admin = CreateBrowserClient(host);
        using var login = await LoginAsync(user, "basic");
        using var adminLogin = await LoginAsync(admin, "administrator");
        Assert.Equal(HttpStatusCode.Redirect, login.Callback.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, adminLogin.Callback.StatusCode);
        var csrf = (await user.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        var codes = await user.GetFromJsonAsync<string[]>("/api/v1/reference/countries", CancellationToken);
        Assert.Equal(249, codes!.Length);
        Assert.Contains("FR", codes);
        using (var invalid = await WriteVehicleAsync(user, HttpMethod.Put, "/api/v1/me/preferences/plate-country", new { countryCode = "ZZ" }, csrf))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using (var saved = await WriteVehicleAsync(user, HttpMethod.Put, "/api/v1/me/preferences/plate-country", new { countryCode = "FR" }, csrf))
            Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
        Assert.Equal("FR", (await GetMeAsync(user)).GetProperty("defaultPlateCountryCode").GetString());
        Assert.Equal(JsonValueKind.Null, (await GetMeAsync(admin)).GetProperty("defaultPlateCountryCode").ValueKind);
    }

    [Fact]
    public async Task ConfiguredRoleNamesAreUsedInsteadOfDefaultNames()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock(), userRole: "driver", adminRole: "operator");
        using var rejectedClient = CreateBrowserClient(host);
        using var rejected = await LoginAsync(rejectedClient, "administrator");
        Assert.Equal(HttpStatusCode.Forbidden, rejected.Callback.StatusCode);

        using var client = CreateBrowserClient(host);
        using var accepted = await LoginAsync(client, "alternate-roles");
        Assert.Equal(HttpStatusCode.Redirect, accepted.Callback.StatusCode);
        Assert.True((await GetMeAsync(client)).GetProperty("isAdmin").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/admin/status", CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task AccessTokenWithoutCarTrackAudienceIsRejected()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var correctRoleWithoutAudience = false;
        string? encodedToken = null;
        using var logs = new CapturedLogs();
        await using var host = CreateHost(connectionString, new TestClock(), KeycloakFixture.NoAudienceClientId,
            inspectToken: token =>
            {
                encodedToken = token.EncodedToken;
                correctRoleWithoutAudience = !token.Audiences.Contains(KeycloakFixture.NoAudienceClientId) &&
                    token.TryGetPayloadValue<JsonElement>("resource_access", out var access) &&
                    access.TryGetProperty(KeycloakFixture.NoAudienceClientId, out var clientRoles) &&
                    clientRoles.GetProperty("roles").EnumerateArray().Any(role => role.GetString() == "user");
            }).WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        using var client = CreateBrowserClient(host);
        using var login = await LoginAsync(client, "no-audience");
        Assert.True(correctRoleWithoutAudience, "Keycloak must issue the required role without the target audience for this test.");
        Assert.Equal(HttpStatusCode.Forbidden, login.Callback.StatusCode);
        Assert.Contains(logs.Messages, message => message.Contains("Keycloak access token validation rejected (SecurityTokenInvalidAudienceException)", StringComparison.Ordinal));
        Assert.False(string.IsNullOrEmpty(encodedToken));
        Assert.DoesNotContain(logs.Messages, message => message.Contains(encodedToken!, StringComparison.Ordinal));
        await using var scope = host.Services.CreateAsyncScope();
        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<CarTrackDbContext>().Users.CountAsync(CancellationToken));
    }

    [Fact]
    public async Task ParallelRealLoginsAndRefreshAcrossHostsPreserveTheLocalUserAndCookie()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        await using var first = CreateHost(connectionString, clock);
        await using var second = CreateHost(connectionString, clock);
        using var firstClient = CreateBrowserClient(first);
        using var secondClient = CreateBrowserClient(second);

        var logins = await Task.WhenAll(LoginAsync(firstClient, "parallel-user"), LoginAsync(secondClient, "parallel-user"));
        using var firstLogin = logins[0];
        using var secondLogin = logins[1];
        Assert.Equal(HttpStatusCode.Redirect, firstLogin.Callback.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, secondLogin.Callback.StatusCode);
        var identity = (await GetMeAsync(firstClient)).GetProperty("id").GetGuid();
        Assert.Equal(identity, (await GetMeAsync(secondClient)).GetProperty("id").GetGuid());

        await using var scope = first.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        Assert.Equal(1, await db.Users.CountAsync(CancellationToken));
        Assert.Equal(2, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM public."UserSessions"
            """).SingleAsync(CancellationToken));

        using var replayClient = second.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = PublicOrigin,
            AllowAutoRedirect = false,
            HandleCookies = false,
        });
        replayClient.DefaultRequestHeaders.Add("Cookie", SessionCookie(firstLogin.Callback).Split(';')[0]);
        Assert.Equal(identity, (await GetMeAsync(replayClient)).GetProperty("id").GetGuid());

        clock.Advance(TimeSpan.FromMinutes(15));
        var results = await Task.WhenAll(GetMeAsync(firstClient), GetMeAsync(replayClient));
        Assert.All(results, result => Assert.Equal(identity, result.GetProperty("id").GetGuid()));

        var csrf = await firstClient.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken);
        using var logout = await firstClient.PostAsync("/auth/logout", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = csrf.GetProperty("requestToken").GetString()! }), CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        using var replay = await replayClient.GetAsync("/api/v1/me", CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal(identity, (await GetMeAsync(secondClient)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task RealRotationAppliesRoleRevocationAndNewLoginRetainsTheLocalIdentity()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        await using var host = CreateHost(connectionString, clock);
        using var client = CreateBrowserClient(host);
        using var login = await LoginAsync(client, "revocable");
        Assert.Equal(HttpStatusCode.Redirect, login.Callback.StatusCode);
        var before = await GetMeAsync(client);
        Assert.True(before.GetProperty("isAdmin").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/admin/status", CancellationToken)).StatusCode);

        await keycloak.SetClientRoleAsync("revocable", "admin", false, CancellationToken);
        clock.Advance(TimeSpan.FromMinutes(15));
        var downgraded = await GetMeAsync(client);
        Assert.False(downgraded.GetProperty("isAdmin").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/status", CancellationToken)).StatusCode);

        await keycloak.SetClientRoleAsync("revocable", "user", false, CancellationToken);
        clock.Advance(TimeSpan.FromMinutes(15));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/me", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/status", CancellationToken)).StatusCode);

        await keycloak.SetClientRoleAsync("revocable", "user", true, CancellationToken);
        using var nextLogin = await LoginAsync(client, "revocable");
        Assert.Equal(HttpStatusCode.Redirect, nextLogin.Callback.StatusCode);
        Assert.Equal(before.GetProperty("id").GetGuid(), (await GetMeAsync(client)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task PersonalLanguageRequiresCsrfAndSurvivesReloginWithoutAllowingAdminToChangeOtherUsers()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock());
        using var userClient = CreateBrowserClient(host);
        using var adminClient = CreateBrowserClient(host);

        using (var anonymous = await SetLanguageAsync(userClient, "de", null))
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var userLogin = await LoginAsync(userClient, "basic");
        using var adminLogin = await LoginAsync(adminClient, "administrator");
        Assert.Equal(HttpStatusCode.Redirect, userLogin.Callback.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, adminLogin.Callback.StatusCode);
        var user = await GetMeAsync(userClient);
        Assert.Equal(JsonValueKind.Null, user.GetProperty("language").ValueKind);

        var userCsrf = (await userClient.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        var adminCsrf = (await adminClient.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;

        using (var missingCsrf = await SetLanguageAsync(userClient, "de", null))
            Assert.Equal(HttpStatusCode.BadRequest, missingCsrf.StatusCode);
        using (var wrongCsrf = await SetLanguageAsync(userClient, "de", adminCsrf))
            Assert.Equal(HttpStatusCode.BadRequest, wrongCsrf.StatusCode);
        using (var invalidLanguage = await SetLanguageAsync(userClient, "fr", userCsrf))
            Assert.Equal(HttpStatusCode.BadRequest, invalidLanguage.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await GetMeAsync(userClient)).GetProperty("language").ValueKind);

        using (var changed = await SetLanguageAsync(userClient, "de", userCsrf))
            Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal("de", (await GetMeAsync(userClient)).GetProperty("language").GetString());

        using var targetingRequest = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/me/preferences")
        {
            Content = JsonContent.Create(new { language = "en", userId = user.GetProperty("id").GetGuid() }),
        };
        targetingRequest.Headers.Add("X-CSRF-TOKEN", adminCsrf);
        using (var targeted = await adminClient.SendAsync(targetingRequest, CancellationToken))
            Assert.Equal(HttpStatusCode.BadRequest, targeted.StatusCode);
        using (var changed = await SetLanguageAsync(adminClient, "en", adminCsrf))
            Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal("de", (await GetMeAsync(userClient)).GetProperty("language").GetString());
        Assert.Equal("en", (await GetMeAsync(adminClient)).GetProperty("language").GetString());

        using var newUserClient = CreateBrowserClient(host);
        using var newLogin = await LoginAsync(newUserClient, "basic");
        Assert.Equal(HttpStatusCode.Redirect, newLogin.Callback.StatusCode);
        var after = await GetMeAsync(newUserClient);
        Assert.Equal(user.GetProperty("id").GetGuid(), after.GetProperty("id").GetGuid());
        Assert.Equal("de", after.GetProperty("language").GetString());

        var csrf = (await newUserClient.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        using (var reset = await SetLanguageAsync(newUserClient, null, csrf))
            Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await GetMeAsync(newUserClient)).GetProperty("language").ValueKind);
    }

    [Fact]
    public async Task ThemePreferenceIsCsrfProtectedAndRemainsPersonalAcrossRelogin()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock());
        using var user = CreateBrowserClient(host);
        using var admin = CreateBrowserClient(host);
        using var userLogin = await LoginAsync(user, "basic");
        using var adminLogin = await LoginAsync(admin, "administrator");
        Assert.Equal(HttpStatusCode.Redirect, userLogin.Callback.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, adminLogin.Callback.StatusCode);
        Assert.Equal("System", (await GetMeAsync(user)).GetProperty("theme").GetString());
        var userCsrf = (await user.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        var adminCsrf = (await admin.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        using (var missing = await SetThemeAsync(user, "Dark", null))
            Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        using (var wrong = await SetThemeAsync(user, "Dark", adminCsrf))
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        using (var invalid = await SetThemeAsync(user, "0", userCsrf))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using (var changed = await SetThemeAsync(user, "Dark", userCsrf))
            Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal("Dark", (await GetMeAsync(user)).GetProperty("theme").GetString());
        Assert.Equal("System", (await GetMeAsync(admin)).GetProperty("theme").GetString());
        using var newUser = CreateBrowserClient(host);
        using var relogin = await LoginAsync(newUser, "basic");
        Assert.Equal(HttpStatusCode.Redirect, relogin.Callback.StatusCode);
        Assert.Equal("Dark", (await GetMeAsync(newUser)).GetProperty("theme").GetString());
        var csrf = (await newUser.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString();
        using (var reset = await SetThemeAsync(newUser, "System", csrf))
            Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal("System", (await GetMeAsync(newUser)).GetProperty("theme").GetString());
    }

    private static async Task<HttpResponseMessage> SetThemeAsync(HttpClient client, string theme, string? csrf)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/me/preferences/theme") { Content = JsonContent.Create(new { theme }) };
        if (csrf is not null)
            request.Headers.Add("X-CSRF-TOKEN", csrf);
        return await client.SendAsync(request, CancellationToken);
    }

    private static async Task<HttpResponseMessage> SetLanguageAsync(HttpClient client, string? language, string? csrf)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/me/preferences")
        {
            Content = JsonContent.Create(new { language }),
        };
        if (csrf is not null)
            request.Headers.Add("X-CSRF-TOKEN", csrf);
        return await client.SendAsync(request, CancellationToken);
    }

    [Fact]
    public async Task DisabledKeycloakAccountLosesAccessAtRevalidation()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        await using var host = CreateHost(connectionString, clock);
        using var client = CreateBrowserClient(host);
        using var login = await LoginAsync(client, "deactivatable");
        Assert.Equal(HttpStatusCode.Redirect, login.Callback.StatusCode);
        await GetMeAsync(client);

        await keycloak.SetEnabledAsync("deactivatable", false, CancellationToken);
        clock.Advance(TimeSpan.FromMinutes(15));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/me", CancellationToken)).StatusCode);
        await using var scope = host.Services.CreateAsyncScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<CarTrackDbContext>().Users.CountAsync(CancellationToken));
    }

    [Fact]
    public async Task LogoutRequiresCsrfAndPerformsCentralKeycloakLogout()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(connectionString, new TestClock());
        using var client = CreateBrowserClient(host);
        using var login = await LoginAsync(client, "logout-user");
        Assert.Equal(HttpStatusCode.Redirect, login.Callback.StatusCode);
        AssertReferenceOnlyCookie(host.Services, login.Callback);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/auth/logout",
            new FormUrlEncodedContent([]), CancellationToken)).StatusCode);
        await GetMeAsync(client);

        var csrf = await client.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken);
        var requestToken = csrf.GetProperty("requestToken").GetString()!;
        using var logout = await client.PostAsync("/auth/logout", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = requestToken }), CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        var location = logout.Headers.Location!;
        AssertKeycloakOrigin(location);
        var query = QueryHelpers.ParseQuery(location.Query);
        Assert.Equal(KeycloakFixture.ClientId, query["client_id"].ToString());
        Assert.Equal($"{KeycloakFixture.PublicUrl}/signout-callback-oidc", query["post_logout_redirect_uri"].ToString());
        Assert.False(query.ContainsKey("id_token_hint"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/me", CancellationToken)).StatusCode);

        await CompleteProviderLogoutAsync(client, login.KeycloakBrowser, location);
    }

    private async Task CompleteProviderLogoutAsync(HttpClient client, HttpClient browser, Uri location)
    {
        using var page = await browser.GetAsync(location, CancellationToken);
        if (page.StatusCode == HttpStatusCode.OK)
        {
            var html = await page.Content.ReadAsStringAsync(CancellationToken);
            var form = ExtractForms(html).Single(candidate => candidate.Contains("name=\"confirmLogout\""));
            var action = FormAction(location, form);
            AssertKeycloakOrigin(action);
            var fields = HiddenFields(form);
            fields.Add(new("confirmLogout", "Logout"));
            using var confirmed = await browser.PostAsync(action, new FormUrlEncodedContent(fields), CancellationToken);
            await CompleteLogoutCallbackAsync(client, confirmed);
        }
        else
        {
            await CompleteLogoutCallbackAsync(client, page);
        }
    }

    private static async Task CompleteLogoutCallbackAsync(HttpClient client, HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var callback = response.Headers.Location!;
        Assert.Equal(client.BaseAddress!.GetLeftPart(UriPartial.Authority), callback.GetLeftPart(UriPartial.Authority));
        Assert.Equal("/signout-callback-oidc", callback.AbsolutePath);
        using var result = await client.GetAsync(callback, CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
    }

    private WebApplicationFactory<Program> CreateHost(string connectionString, TestClock clock,
        string clientId = KeycloakFixture.ClientId, string userRole = "user", string adminRole = "admin",
        Action<JsonWebToken>? inspectToken = null, bool developmentHttp = false) =>
        CarTrackTestHost.Create(connectionString).WithWebHostBuilder(builder => builder
            .UseEnvironment(developmentHttp ? "Development" : "Testing")
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:Authority"] = keycloak.Authority,
                ["Authentication:ClientId"] = clientId,
                ["Authentication:ClientSecret"] = keycloak.ClientSecret,
                ["Authentication:UserRole"] = userRole,
                ["Authentication:AdminRole"] = adminRole,
                ["App:PublicUrl"] = developmentHttp ? KeycloakFixture.DevelopmentPublicUrl : KeycloakFixture.PublicUrl,
            }))
            .ConfigureServices(services =>
            {
                services.AddSingleton<TimeProvider>(clock);
                services.Configure<OpenIdConnectOptions>("Keycloak", options =>
                    options.BackchannelHttpHandler = inspectToken is null ? keycloak.CreateHandler() :
                        new AccessTokenInspectionHandler(keycloak.CreateHandler(), inspectToken));
                services.AddHttpClient("KeycloakTokenEndpoint").ConfigurePrimaryHttpMessageHandler(keycloak.CreateHandler);
            }));

    private static HttpClient CreateBrowserClient(WebApplicationFactory<Program> host, Uri? origin = null) => host.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = origin ?? PublicOrigin, AllowAutoRedirect = false, HandleCookies = true });

    private async Task<LoginResult> LoginAsync(HttpClient client, string username)
    {
        using var challenge = await client.GetAsync("/auth/login", CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        var location = challenge.Headers.Location!;
        AssertKeycloakOrigin(location);

        var browser = new HttpClient(keycloak.CreateHandler());
        try
        {
            using var page = await GetKeycloakLoginPageAsync(browser, location);
            location = page.RequestMessage!.RequestUri!;
            var html = await page.Content.ReadAsStringAsync(CancellationToken);
            Assert.True(page.StatusCode == HttpStatusCode.OK,
                $"Keycloak login page returned {(int)page.StatusCode}. " +
                string.Join(", ", new[] { "Cookie not found", "Invalid parameter", "Invalid redirect", "Invalid request", "HTTPS required", "Restart login", "Login timeout", "Authentication session" }
                    .Where(message => html.Contains(message, StringComparison.OrdinalIgnoreCase))));
            var form = ExtractForms(html).Single(candidate => Attribute(candidate, "id") == "kc-form-login");
            var action = FormAction(location, form);
            AssertKeycloakOrigin(action);
            var fields = HiddenFields(form);
            fields.Add(new("username", username));
            fields.Add(new("password", keycloak.UserPassword));

            using var auth = await browser.PostAsync(action, new FormUrlEncodedContent(fields), CancellationToken);
            HttpResponseMessage callback;
            if (auth.StatusCode == HttpStatusCode.Redirect)
            {
                var target = auth.Headers.Location!;
                AssertCallback(target, client.BaseAddress!);
                Assert.True(QueryHelpers.ParseQuery(target.Query).ContainsKey("state"), "The callback query must contain state.");
                callback = await client.GetAsync(target, CancellationToken);
            }
            else
            {
                Assert.Equal(HttpStatusCode.OK, auth.StatusCode);
                var callbackHtml = await auth.Content.ReadAsStringAsync(CancellationToken);
                var callbackForm = ExtractForms(callbackHtml).Single();
                var target = FormAction(action, callbackForm);
                AssertCallback(target, client.BaseAddress!);
                var callbackFields = HiddenFields(callbackForm);
                Assert.True(callbackFields.Any(field => field.Key == "state" && field.Value.Length > 0), "The callback form must contain state.");
                callback = await client.PostAsync(target, new FormUrlEncodedContent(callbackFields), CancellationToken);
            }

            return new LoginResult(callback, browser);
        }
        catch
        {
            browser.Dispose();
            throw;
        }
    }

    private async Task<HttpResponseMessage> GetKeycloakLoginPageAsync(HttpClient browser, Uri location)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            AssertKeycloakOrigin(location);
            var response = await browser.GetAsync(location, CancellationToken);
            if (response.StatusCode != HttpStatusCode.Redirect)
                return response;

            var redirect = new Uri(location, response.Headers.Location!);
            response.Dispose();
            location = redirect;
        }

        throw new InvalidOperationException("Keycloak did not reach the login form.");
    }

    private static void AssertCallback(Uri uri, Uri origin)
    {
        Assert.Equal(origin.GetLeftPart(UriPartial.Authority), uri.GetLeftPart(UriPartial.Authority));
        Assert.Equal("/signin-oidc", uri.AbsolutePath);
    }

    private void AssertKeycloakOrigin(Uri uri) =>
        Assert.Equal(new Uri(keycloak.Authority).GetLeftPart(UriPartial.Authority), uri.GetLeftPart(UriPartial.Authority));

    private static async Task<JsonElement> GetMeAsync(HttpClient client) =>
        await client.GetFromJsonAsync<JsonElement>("/api/v1/me", CancellationToken);

    private static void AssertReferenceOnlyCookie(IServiceProvider services, HttpResponseMessage response)
    {
        var cookie = SessionCookie(response);
        Assert.True(cookie.Contains("secure", StringComparison.OrdinalIgnoreCase), "Session cookie must be Secure.");
        Assert.True(cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase), "Session cookie must be HttpOnly.");
        var encoded = cookie.Split(';')[0]["__Host-CarTrack.Session=".Length..];
        var format = services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get("CarTrackCookie").TicketDataFormat;
        var ticket = format.Unprotect(encoded);
        Assert.NotNull(ticket);
        var claim = Assert.Single(ticket.Principal.Claims);
        Assert.Equal("cartrack:session_id", claim.Type);
        Assert.True(Guid.TryParse(claim.Value, out _));
        Assert.True(!ticket.Properties.GetTokens().Any(), "Session cookie must contain no identity provider tokens.");
    }

    private static string SessionCookie(HttpResponseMessage response) => response.Headers.GetValues("Set-Cookie").Single(value =>
        value.StartsWith("__Host-CarTrack.Session=", StringComparison.Ordinal));

    private static IEnumerable<string> ExtractForms(string html) =>
        Regex.Matches(html, "<form\\b[^>]*>.*?</form>", RegexOptions.IgnoreCase | RegexOptions.Singleline,
            TimeSpan.FromSeconds(1)).Select(match => match.Value);

    private static string? Attribute(string element, string name)
    {
        var startTag = element[..(element.IndexOf('>') + 1)];
        var match = Regex.Match(startTag, $"\\b{Regex.Escape(name)}\\s*=\\s*[\"']([^\"']*)[\"']",
            RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value) : null;
    }

    private static Uri FormAction(Uri baseUri, string form) => new(baseUri, Attribute(form, "action")!);

    private static List<KeyValuePair<string, string>> HiddenFields(string form) =>
        Regex.Matches(form, "<input\\b[^>]*>", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1))
            .Select(match => match.Value)
            .Where(input => string.Equals(Attribute(input, "type"), "hidden", StringComparison.OrdinalIgnoreCase) &&
                Attribute(input, "name") is not null)
            .Select(input => new KeyValuePair<string, string>(Attribute(input, "name")!, Attribute(input, "value") ?? string.Empty))
            .ToList();

    private sealed class LoginResult(HttpResponseMessage callback, HttpClient keycloakBrowser) : IDisposable
    {
        public HttpResponseMessage Callback { get; } = callback;
        public HttpClient KeycloakBrowser { get; } = keycloakBrowser;
        public void Dispose()
        {
            Callback.Dispose();
            KeycloakBrowser.Dispose();
        }
    }

    private sealed class AccessTokenInspectionHandler(HttpMessageHandler inner, Action<JsonWebToken> inspectToken)
        : DelegatingHandler(inner)
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode && request.RequestUri?.AbsolutePath.EndsWith("/token", StringComparison.Ordinal) == true)
            {
                await response.Content.LoadIntoBufferAsync(cancellationToken);
                var payload = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
                inspectToken(new JsonWebToken(payload.GetProperty("access_token").GetString()!));
            }
            return response;
        }
    }

    private sealed class TestClock : TimeProvider
    {
        private long ticks = DateTimeOffset.UtcNow.UtcTicks;
        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref ticks), TimeSpan.Zero);
        public void Advance(TimeSpan span) => Interlocked.Add(ref ticks, span.Ticks);
    }
}
