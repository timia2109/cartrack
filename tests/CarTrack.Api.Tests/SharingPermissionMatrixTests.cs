using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CarTrack.Domain.Images;
using CarTrack.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CarTrack.Api.Tests;

public sealed partial class KeycloakAuthenticationTests
{
    [Fact]
    public async Task SharingPermissionMatrixSeparatesSixAccountsForBothAuthenticationMethods()
    {
        var clock = new TestClock();
        await using var host = CreateHost(await postgres.CreateDatabaseAsync(CancellationToken), clock);
        using var a = await CreateMatrixAccountAsync(host, "basic");
        using var b = await CreateMatrixAccountAsync(host, "parallel-user");
        using var c = await CreateMatrixAccountAsync(host, "logout-user");
        using var d = await CreateMatrixAccountAsync(host, "sharing-driver");
        using var e = await CreateMatrixAccountAsync(host, "administrator");
        using var f = await CreateMatrixAccountAsync(host, "sharing-pending");
        var accounts = new[] { a, b, c, d, e, f };
        const string invitations = "/api/v1/sharing/invitations";
        const string vin = "TEST0000000000002";
        const string originalColor = "Fictional red";
        const string currentColor = "Fictional blue";
        const string plateValue = "ZZ-FX 207";
        var initialProfile = new { manufacturerName = "Fictional", modelName = "Matrix", vin, color = originalColor, notes = "Private owner note" };
        var currentProfile = new { manufacturerName = "Fictional", modelName = "Matrix", vin, color = currentColor, notes = "Private co-owner note" };
        var created = await MatrixJsonAsync(a.Browser, a.Csrf, HttpMethod.Post, "/api/v1/vehicles", initialProfile, HttpStatusCode.Created);
        var originalId = created.GetProperty("id").GetGuid();
        var originalRoute = MatrixVehicle(originalId);
        a.VehicleId = originalId;
        await MatrixJsonAsync(a.Key, null, HttpMethod.Post, originalRoute + "/technical-details", new { powerKw = 110 }, HttpStatusCode.Created);
        var plate = new { plate = new { countryCode = "DE", displayValue = plateValue }, validFrom = new { year = 2020 }, isPrimary = true };
        await MatrixJsonAsync(a.Browser, a.Csrf, HttpMethod.Post, originalRoute + "/plate-assignments", plate, HttpStatusCode.Created);
        var ownership = await MatrixJsonAsync(a.Browser, a.Csrf, HttpMethod.Post, originalRoute + "/ownership-periods",
            new { from = new { year = 2020 }, status = "Current", type = "Ownership" }, HttpStatusCode.Created);
        var periodId = ownership.GetProperty("id").GetGuid();
        var drive = await MatrixJsonAsync(a.Key, null, HttpMethod.Post, originalRoute + "/driving-events",
            new { date = new { year = 2021 }, manualDistanceKm = 42, notes = "Private driver note" }, HttpStatusCode.Created);
        var driveId = drive.GetProperty("id").GetGuid();
        await MatrixJsonAsync(a.Browser, a.Csrf, HttpMethod.Post, originalRoute + "/odometer", new { requestId = Guid.NewGuid(), kilometers = 1000 }, HttpStatusCode.OK);
        var imageBytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "VehicleImages", "portable.webp"), CancellationToken);
        var image = VehicleImage.CreateUpload(a.Id, originalId, imageBytes, imageBytes, 320, 240, clock.GetUtcNow());
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            db.VehicleImages.Add(image);
            await db.SaveChangesAsync(CancellationToken);
        }

        async Task<Guid> InviteAsync(MatrixAccount recipient, Guid? drivingEventId = null)
        {
            return (await MatrixJsonAsync(a.Key, null, HttpMethod.Post, invitations,
                new { vehicleId = originalId, recipientId = recipient.Id, drivingEventId,
                    confirmHistoricalProfile = drivingEventId.HasValue, imageIds = drivingEventId.HasValue ? new[] { image.Id } : [] },
                HttpStatusCode.Created)).GetProperty("id").GetGuid();
        }
        foreach (var member in new[] { b, c })
        {
            var invitationId = await InviteAsync(member);
            member.VehicleId = (await MatrixJsonAsync(member.Browser, member.Csrf, HttpMethod.Post, $"{invitations}/{invitationId}/accept", null,
                HttpStatusCode.OK)).GetProperty("vehicleId").GetGuid();
        }
        var invitationForDriver = await InviteAsync(d, driveId);
        d.VehicleId = (await MatrixJsonAsync(d.Key, null, HttpMethod.Post, $"{invitations}/{invitationForDriver}/accept", null,
            HttpStatusCode.OK)).GetProperty("vehicleId").GetGuid();
        var driverRoute = MatrixVehicle(d.VehicleId) + $"/driving-events/{driveId}";
        using (var transferred = await d.Browser.GetAsync(driverRoute, CancellationToken))
        {
            Assert.Equal(JsonValueKind.Null, (await transferred.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("notes").ValueKind);
            await MatrixJsonAsync(d.Key, null, HttpMethod.Put, driverRoute,
                new { date = new { year = 2021 }, manualDistanceKm = 42, notes = "Driver's private note" }, HttpStatusCode.OK, transferred.Headers.ETag!.Tag);
        }
        var pendingId = await InviteAsync(f);
        var today = DateOnly.Parse((await GetMeAsync(c.Browser)).GetProperty("today").GetString()!);
        await MatrixStatusAsync(c.Key, null, HttpMethod.Post, MatrixVehicle(c.VehicleId) + "/ownership/end",
            new { date = new { year = today.Year, month = today.Month, day = today.Day } }, HttpStatusCode.NoContent);

        var bRoute = MatrixVehicle(b.VehicleId);
        using (var before = await b.Browser.GetAsync(bRoute, CancellationToken))
            await MatrixJsonAsync(b.Key, null, HttpMethod.Put, bRoute, currentProfile, HttpStatusCode.OK, before.Headers.ETag!.Tag);
        clock.Advance(TimeSpan.FromMinutes(1));
        await MatrixJsonAsync(b.Key, null, HttpMethod.Post, bRoute + "/odometer", new { requestId = Guid.NewGuid(), kilometers = 2000 }, HttpStatusCode.OK);
        var snapshotImages = new Dictionary<MatrixAccount, Guid>();
        foreach (var member in accounts.Where(account => account.VehicleId != Guid.Empty))
        {
            var gallery = await member.Key.GetFromJsonAsync<JsonElement>(MatrixVehicle(member.VehicleId) + "/images", CancellationToken);
            snapshotImages[member] = Assert.Single(gallery.GetProperty("images").EnumerateArray()).GetProperty("id").GetGuid();
        }
        foreach (var account in accounts)
        foreach (var (client, csrf) in account.Access)
        foreach (var (member, memberImageId) in snapshotImages)
            await MatrixStatusAsync(client, csrf, HttpMethod.Get, $"{MatrixVehicle(member.VehicleId)}/images/{memberImageId}/content", null,
                account == member ? HttpStatusCode.OK : HttpStatusCode.NotFound);
        // A shared image is deleted after the former owner's and driver's snapshots have been created.
        // Its binary content must remain available to C and D through their own image references.
        var bImages = await b.Key.GetFromJsonAsync<JsonElement>(bRoute + "/images", CancellationToken);
        var bImage = Assert.Single(bImages.GetProperty("images").EnumerateArray());
        var bImageId = bImage.GetProperty("id").GetGuid();
        await MatrixStatusAsync(b.Browser, b.Csrf, HttpMethod.Delete, $"{bRoute}/images/{bImageId}", null, HttpStatusCode.NoContent,
            $"\"{bImage.GetProperty("version").GetGuid():D}\"");
        var originalImageRoute = $"{originalRoute}/images/{image.Id}/content";

        foreach (var account in accounts)
        foreach (var (client, csrf) in account.Access)
        {
            var ownsReference = account.VehicleId != Guid.Empty;
            var active = account == a || account == b;
            var historical = account == c || account == d;
            var route = MatrixVehicle(account.VehicleId);
            foreach (var foreign in accounts.Where(other => other.VehicleId != Guid.Empty && other != account))
            {
                var foreignRoute = MatrixVehicle(foreign.VehicleId);
                foreach (var suffix in new[] { "", "/technical-details", "/owners", "/odometer", "/plate-assignments", "/images", "/ownership-periods", "/driving-events", "/profile-export", "/deletion-preview" })
                    await MatrixStatusAsync(client, csrf, HttpMethod.Get, foreignRoute + suffix, null, HttpStatusCode.NotFound);
                await MatrixStatusAsync(client, csrf, HttpMethod.Put, foreignRoute, currentProfile, HttpStatusCode.NotFound, $"\"{Guid.NewGuid():D}\"");
                await MatrixStatusAsync(client, csrf, HttpMethod.Post, foreignRoute + "/technical-details", new { powerKw = 201 }, HttpStatusCode.NotFound);
                await MatrixStatusAsync(client, csrf, HttpMethod.Post, foreignRoute + "/plate-assignments", plate, HttpStatusCode.NotFound);
                await MatrixStatusAsync(client, csrf, HttpMethod.Post, foreignRoute + "/ownership-periods",
                    new { from = new { year = 2020 }, status = "Current", type = "Ownership" }, HttpStatusCode.NotFound);
                await MatrixStatusAsync(client, csrf, HttpMethod.Post, foreignRoute + "/driving-events", new { date = new { year = 2022 }, manualDistanceKm = 3 }, HttpStatusCode.NotFound);
                await MatrixStatusAsync(client, csrf, HttpMethod.Post, foreignRoute + "/odometer", new { requestId = Guid.NewGuid(), kilometers = 33 }, HttpStatusCode.NotFound);
                await MatrixStatusAsync(client, csrf, HttpMethod.Post, foreignRoute + "/ownership/end", new { date = new { year = today.Year, month = today.Month, day = today.Day } }, HttpStatusCode.NotFound);
            }
            if (account != d)
            {
                await MatrixStatusAsync(client, csrf, HttpMethod.Get, $"{MatrixVehicle(d.VehicleId)}/driving-events/{driveId}", null, HttpStatusCode.NotFound);
                await MatrixStatusAsync(client, csrf, HttpMethod.Put, $"{MatrixVehicle(d.VehicleId)}/driving-events/{driveId}",
                    new { date = new { year = 2021 }, manualDistanceKm = 50 }, HttpStatusCode.NotFound, $"\"{Guid.NewGuid():D}\"");
            }
            if (account != a)
            {
                await MatrixStatusAsync(client, csrf, HttpMethod.Get, originalImageRoute, null, HttpStatusCode.NotFound);
                await MatrixStatusAsync(client, csrf, HttpMethod.Get, $"{originalRoute}/ownership-periods/{periodId}", null, HttpStatusCode.NotFound);
            }
            var vehicles = await client.GetFromJsonAsync<JsonElement>("/api/v1/vehicles", CancellationToken);
            Assert.Equal(ownsReference ? 1 : 0, vehicles.GetProperty("total").GetInt32());
            var search = await MatrixJsonAsync(client, csrf, HttpMethod.Post, "/api/v1/search", new { text = "Fictional Matrix" }, HttpStatusCode.OK);
            Assert.Equal(ownsReference ? 1 : 0, search.GetProperty("private").GetProperty("total").GetInt32());
            if (ownsReference)
                Assert.Equal(account.VehicleId, search.GetProperty("private").GetProperty("vehicles")[0].GetProperty("id").GetGuid());
            var lookup = await MatrixJsonAsync(client, csrf, HttpMethod.Post, "/api/v1/vehicles/lookup", new { vin, plate = plateValue, countryCode = "DE" }, HttpStatusCode.OK);
            if (ownsReference)
                Assert.Equal(account.VehicleId, lookup.GetProperty("vinVehicle").GetProperty("id").GetGuid());
            else
                Assert.Equal(JsonValueKind.Null, lookup.GetProperty("vinVehicle").ValueKind);
            var timeline = await client.GetFromJsonAsync<JsonElement>("/api/v1/history", CancellationToken);
            Assert.All(timeline.GetProperty("entries").EnumerateArray(), entry => Assert.Equal(account.VehicleId, entry.GetProperty("vehicleId").GetGuid()));
            Assert.Equal(ownsReference ? 1 : 0, timeline.GetProperty("total").GetInt32());
            var garage = await client.GetFromJsonAsync<JsonElement>("/api/v1/garage?current=true", CancellationToken);
            Assert.Equal(active ? 1 : 0, garage.GetProperty("total").GetInt32());
            var statistics = await client.GetFromJsonAsync<JsonElement>("/api/v1/statistics", CancellationToken);
            Assert.Equal(account == d ? 1 : 0, statistics.GetProperty("totals").GetProperty("drivingEvents").GetInt32());
            var inbox = await client.GetFromJsonAsync<JsonElement>(invitations, CancellationToken);
            var relevant = inbox.GetProperty("invitations").EnumerateArray().Where(entry => entry.GetProperty("id").GetGuid() == pendingId).ToArray();
            Assert.Equal(account == a || account == f ? 1 : 0, relevant.Length);
            if (account == f)
            {
                Assert.Equal("Pending", relevant[0].GetProperty("status").GetString());
                Assert.Equal(JsonValueKind.Null, relevant[0].GetProperty("vehicleId").ValueKind);
                Assert.DoesNotContain("Private owner note", relevant[0].GetRawText());
            }
            if (account != f)
                await MatrixStatusAsync(client, csrf, HttpMethod.Post, $"{invitations}/{pendingId}/accept", null, HttpStatusCode.NotFound);
            if (account != a)
                await MatrixStatusAsync(client, csrf, HttpMethod.Post, $"{invitations}/{pendingId}/cancel", null, HttpStatusCode.NotFound);
            if (!ownsReference) continue;

            var profile = await client.GetFromJsonAsync<JsonElement>(route, CancellationToken);
            Assert.Equal(historical, profile.GetProperty("isReadOnly").GetBoolean());
            Assert.Equal(active ? currentColor : originalColor, profile.GetProperty("color").GetString());
            Assert.Equal(account == a ? "Private owner note" : account == b ? "Private co-owner note" : null, profile.GetProperty("notes").GetString());
            var owners = await client.GetFromJsonAsync<JsonElement>(route + "/owners", CancellationToken);
            Assert.Equal(active ? 2 : 0, owners.GetProperty("owners").GetArrayLength());
            var assignments = await client.GetFromJsonAsync<JsonElement>(route + "/plate-assignments", CancellationToken);
            Assert.Equal(account == d ? 0 : 1, assignments.GetArrayLength());
            if (account == d)
            {
                var observations = await client.GetFromJsonAsync<JsonElement>($"{route}/driving-events/{driveId}/plate-observations", CancellationToken);
                Assert.Equal(plateValue, Assert.Single(observations.EnumerateArray()).GetProperty("plate").GetProperty("displayValue").GetString());
            }
            var technical = await client.GetFromJsonAsync<JsonElement>(route + "/technical-details", CancellationToken);
            Assert.Equal(110, technical.GetProperty("profile").GetProperty("powerKw").GetInt32());
            var history = await client.GetFromJsonAsync<JsonElement>(route + "/driving-events", CancellationToken);
            var entries = history.GetProperty("events").EnumerateArray().ToArray();
            Assert.Equal(account == c ? 0 : 1, entries.Length);
            if (entries.Length == 1)
            {
                Assert.Equal(d.Id, entries[0].GetProperty("driver").GetProperty("id").GetGuid());
                Assert.Equal(account == d, entries[0].GetProperty("canEdit").GetBoolean());
                Assert.Equal(account == d ? "Driver's private note" : null, entries[0].GetProperty("notes").GetString());
            }
            var measurements = await client.GetFromJsonAsync<JsonElement>(route + "/odometer", CancellationToken);
            if (active || account == c)
                Assert.Equal(active ? 2000 : 1000, measurements.GetProperty("kilometers").GetInt32());
            var gallery = await client.GetFromJsonAsync<JsonElement>(route + "/images", CancellationToken);
            var images = gallery.GetProperty("images").EnumerateArray().ToArray();
            Assert.Equal(historical ? 1 : 0, images.Length);
            if (historical)
            {
                var localImageId = images[0].GetProperty("id").GetGuid();
                using var binary = await client.GetAsync($"{route}/images/{localImageId}/content", CancellationToken);
                Assert.Equal(HttpStatusCode.OK, binary.StatusCode);
                Assert.Equal(imageBytes, await binary.Content.ReadAsByteArrayAsync(CancellationToken));
                await MatrixStatusAsync(client, csrf, HttpMethod.Delete, $"{route}/images/{localImageId}", null, HttpStatusCode.BadRequest,
                    $"\"{images[0].GetProperty("version").GetGuid():D}\"");
                await MatrixStatusAsync(client, csrf, HttpMethod.Put, route, currentProfile, HttpStatusCode.BadRequest,
                    $"\"{profile.GetProperty("version").GetGuid():D}\"");
                await MatrixStatusAsync(client, csrf, HttpMethod.Post, route + "/odometer", new { requestId = Guid.NewGuid(), kilometers = 3000 }, HttpStatusCode.BadRequest);
                await MatrixStatusAsync(client, csrf, HttpMethod.Post, route + "/plate-assignments", plate, HttpStatusCode.BadRequest);
                await MatrixStatusAsync(client, csrf, HttpMethod.Post, route + "/technical-details", new { powerKw = 200 }, HttpStatusCode.Conflict);
            }
            using var exported = await client.GetAsync(route + "/profile-export", CancellationToken);
            Assert.Equal(HttpStatusCode.OK, exported.StatusCode);
            Assert.Equal("application/zip", exported.Content.Headers.ContentType?.MediaType);
        }

        foreach (var account in accounts)
        foreach (var (client, csrf) in account.Access)
        {
            var recycle = await client.GetFromJsonAsync<JsonElement>("/api/v1/recycle-bin", CancellationToken);
            var entries = recycle.GetProperty("entries").EnumerateArray().ToArray();
            Assert.Equal(account == a || account == b ? 1 : 0, entries.Length);
            if (entries.Length == 1)
            {
                Assert.Equal("VehicleImage", entries[0].GetProperty("kind").GetString());
                var id = entries[0].GetProperty("id").GetGuid();
                await MatrixStatusAsync(client, csrf, HttpMethod.Get, $"/api/v1/recycle-bin/{account.VehicleId}/VehicleImage/{id}", null, HttpStatusCode.OK);
                await MatrixStatusAsync(client, csrf, HttpMethod.Get, $"/api/v1/recycle-bin/{account.VehicleId}/VehicleImage/{id}/purge-preview", null, HttpStatusCode.OK);
            }
            if (account != b)
            {
                var foreignRecycle = $"/api/v1/recycle-bin/{b.VehicleId}/VehicleImage/{bImageId}";
                await MatrixStatusAsync(client, csrf, HttpMethod.Get, foreignRecycle, null, HttpStatusCode.NotFound);
                await MatrixStatusAsync(client, csrf, HttpMethod.Get, foreignRecycle + "/purge-preview", null, HttpStatusCode.NotFound);
                await MatrixStatusAsync(client, csrf, HttpMethod.Post, foreignRecycle + "/restore", new { }, HttpStatusCode.NotFound, $"\"{Guid.NewGuid():D}\"");
                await MatrixStatusAsync(client, csrf, HttpMethod.Post, foreignRecycle + "/purge", new { confirmPermanentDeletion = true }, HttpStatusCode.NotFound, $"\"{Guid.NewGuid():D}\"");
            }
        }
        // Both active owners can manage the same deleted resource through their respective references.
        var bRecycle = $"/api/v1/recycle-bin/{b.VehicleId}/VehicleImage/{bImageId}";
        using (var details = await b.Browser.GetAsync(bRecycle, CancellationToken))
            await MatrixJsonAsync(b.Key, null, HttpMethod.Post, bRecycle + "/restore", new { }, HttpStatusCode.OK, details.Headers.ETag!.Tag);
        var restored = Assert.Single((await a.Browser.GetFromJsonAsync<JsonElement>(originalRoute + "/images", CancellationToken)).GetProperty("images").EnumerateArray());
        var restoredId = restored.GetProperty("id").GetGuid();
        await MatrixStatusAsync(a.Key, null, HttpMethod.Delete, $"{originalRoute}/images/{restoredId}", null, HttpStatusCode.NoContent,
            $"\"{restored.GetProperty("version").GetGuid():D}\"");
        using (var preview = await b.Key.GetAsync(bRecycle + "/purge-preview", CancellationToken))
            await MatrixStatusAsync(b.Browser, b.Csrf, HttpMethod.Post, bRecycle + "/purge", new { confirmPermanentDeletion = true }, HttpStatusCode.NoContent, preview.Headers.ETag!.Tag);
        foreach (var historical in new[] { c, d })
        foreach (var (client, csrf) in historical.Access)
            await MatrixStatusAsync(client, csrf, HttpMethod.Get, $"{MatrixVehicle(historical.VehicleId)}/images/{snapshotImages[historical]}/content", null, HttpStatusCode.OK);
        await MatrixStatusAsync(f.Browser, f.Csrf, HttpMethod.Post, $"{invitations}/{pendingId}/decline", null, HttpStatusCode.NoContent);
        await MatrixStatusAsync(f.Key, null, HttpMethod.Post, $"{invitations}/{pendingId}/decline", null, HttpStatusCode.NoContent);
    }

    private async Task<MatrixAccount> CreateMatrixAccountAsync(WebApplicationFactory<Program> host, string username)
    {
        var browser = CreateBrowserClient(host);
        using var login = await LoginAsync(browser, username);
        var me = await GetMeAsync(browser);
        var csrf = (await browser.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        var keyData = await MatrixJsonAsync(browser, csrf, HttpMethod.Post, "/api/v1/me/api-keys", new { name = "Matrix fixture" }, HttpStatusCode.Created);
        var key = CreateBrowserClient(host);
        key.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", keyData.GetProperty("secret").GetString());
        Assert.Equal(me.GetProperty("id").GetGuid(), (await GetMeAsync(key)).GetProperty("id").GetGuid());
        return new MatrixAccount(me.GetProperty("id").GetGuid(), browser, csrf, key);
    }

    private static string MatrixVehicle(Guid id) => $"/api/v1/vehicles/{id}";

    private static async Task<JsonElement> MatrixJsonAsync(HttpClient client, string? csrf, HttpMethod method,
        string route, object? body, HttpStatusCode expected, string? version = null)
    {
        using var response = await WriteVehicleAsync(client, method, route, body, csrf, version);
        Assert.True(response.StatusCode == expected, $"{method} {route}: expected {expected}, got {response.StatusCode}.");
        return await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
    }

    private static async Task MatrixStatusAsync(HttpClient client, string? csrf, HttpMethod method,
        string route, object? body, HttpStatusCode expected, string? version = null)
    {
        using var response = await WriteVehicleAsync(client, method, route, body, csrf, version);
        Assert.True(response.StatusCode == expected, $"{method} {route}: expected {expected}, got {response.StatusCode}.");
    }

    private sealed class MatrixAccount(Guid id, HttpClient browser, string csrf, HttpClient key) : IDisposable
    {
        public Guid Id { get; } = id;
        public Guid VehicleId { get; set; }
        public HttpClient Browser { get; } = browser;
        public string Csrf { get; } = csrf;
        public HttpClient Key { get; } = key;
        public (HttpClient Client, string? Csrf)[] Access => [(Browser, Csrf), (Key, null)];
        public void Dispose() { Browser.Dispose(); Key.Dispose(); }
    }
}
