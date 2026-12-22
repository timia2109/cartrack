using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace CarTrack.Api.Tests;

public sealed partial class KeycloakAuthenticationTests
{
    [Fact]
    public async Task DriveInvitationTransfersOneIdentityAndKeepsTheOriginalChronologyReadOnly()
    {
        await using var host = CreateHost(await postgres.CreateDatabaseAsync(CancellationToken), new TestClock());
        using var owner = CreateBrowserClient(host);
        using var driver = CreateBrowserClient(host);
        using var ownerLogin = await LoginAsync(owner, "basic");
        using var driverLogin = await LoginAsync(driver, "parallel-user");
        var driverId = (await GetMeAsync(driver)).GetProperty("id").GetGuid();
        var ownerCsrf = (await owner.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        var driverCsrf = (await driver.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        using var vehicle = await WriteVehicleAsync(owner, HttpMethod.Post, "/api/v1/vehicles",
            new { manufacturerName = "Fictional", modelName = "Drive", color = "Red" }, ownerCsrf);
        Assert.Equal(HttpStatusCode.Created, vehicle.StatusCode);
        var vehicleId = (await vehicle.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
        var route = $"/api/v1/vehicles/{vehicleId}";
        using var driven = await WriteVehicleAsync(owner, HttpMethod.Post, route + "/driving-events",
            new { date = new { year = 2021 }, manualDistanceKm = 42, notes = "Private drive note" }, ownerCsrf);
        Assert.Equal(HttpStatusCode.Created, driven.StatusCode);
        var driveData = await driven.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var driveId = driveData.GetProperty("id").GetGuid();
        const string invitations = "/api/v1/sharing/invitations";
        using var proposed = await WriteVehicleAsync(owner, HttpMethod.Post, invitations,
            new { vehicleId, recipientId = driverId, drivingEventId = driveId, confirmHistoricalProfile = false }, ownerCsrf);
        Assert.Equal(HttpStatusCode.Created, proposed.StatusCode);
        var invitationId = (await proposed.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
        using var accepted = await WriteVehicleAsync(driver, HttpMethod.Post, $"{invitations}/{invitationId}/accept", null, driverCsrf);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var snapshotId = (await accepted.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("vehicleId").GetGuid();
        var snapshotRoute = $"/api/v1/vehicles/{snapshotId}";
        var snapshot = await driver.GetFromJsonAsync<JsonElement>(snapshotRoute, CancellationToken);
        Assert.True(snapshot.GetProperty("isReadOnly").GetBoolean());
        Assert.Equal(JsonValueKind.Null, snapshot.GetProperty("color").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await driver.GetAsync(route, CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{snapshotRoute}/driving-events/{driveId}", CancellationToken)).StatusCode);
        var originalHistory = await owner.GetFromJsonAsync<JsonElement>(route + "/driving-events", CancellationToken);
        var foreignRow = Assert.Single(originalHistory.GetProperty("events").EnumerateArray());
        Assert.Equal(driveId, foreignRow.GetProperty("id").GetGuid());
        Assert.Equal(vehicleId, foreignRow.GetProperty("vehicleId").GetGuid());
        Assert.Equal(driverId, foreignRow.GetProperty("driver").GetProperty("id").GetGuid());
        Assert.False(foreignRow.GetProperty("canEdit").GetBoolean());
        Assert.Equal(JsonValueKind.Null, foreignRow.GetProperty("notes").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{route}/driving-events/{driveId}", CancellationToken)).StatusCode);
        using var denied = await WriteVehicleAsync(owner, HttpMethod.Put, $"{route}/driving-events/{driveId}",
            new { manualDistanceKm = 45 }, ownerCsrf, $"\"{foreignRow.GetProperty("version").GetGuid():D}\"");
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        var ownHistory = await driver.GetFromJsonAsync<JsonElement>(snapshotRoute + "/driving-events", CancellationToken);
        Assert.True(Assert.Single(ownHistory.GetProperty("events").EnumerateArray()).GetProperty("canEdit").GetBoolean());
        var ownerStatistics = await owner.GetFromJsonAsync<JsonElement>("/api/v1/statistics", CancellationToken);
        var driverStatistics = await driver.GetFromJsonAsync<JsonElement>("/api/v1/statistics", CancellationToken);
        Assert.Equal(0, ownerStatistics.GetProperty("totals").GetProperty("drivingEvents").GetInt32());
        Assert.Equal(1, driverStatistics.GetProperty("totals").GetProperty("drivingEvents").GetInt32());
    }

    [Fact]
    public async Task OwnershipInvitationsRequireRecipientConsentAndDoNotExposeOriginalPrivateIds()
    {
        var clock = new TestClock();
        await using var host = CreateHost(await postgres.CreateDatabaseAsync(CancellationToken), clock);
        using var owner = CreateBrowserClient(host);
        using var recipient = CreateBrowserClient(host);
        using var foreign = CreateBrowserClient(host);
        using var ownerLogin = await LoginAsync(owner, "basic");
        using var recipientLogin = await LoginAsync(recipient, "parallel-user");
        using var foreignLogin = await LoginAsync(foreign, "administrator");
        var recipientId = (await GetMeAsync(recipient)).GetProperty("id").GetGuid();
        var ownerCsrf = (await owner.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        var recipientCsrf = (await recipient.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        var foreignCsrf = (await foreign.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        var search = await owner.GetFromJsonAsync<JsonElement>("/api/v1/sharing/users?q=parallel-user", CancellationToken);
        var found = Assert.Single(search.GetProperty("users").EnumerateArray());
        Assert.Equal(recipientId, found.GetProperty("id").GetGuid());
        Assert.Equal("parallel-user", found.GetProperty("userName").GetString());
        Assert.False(found.TryGetProperty("subject", out _));
        Assert.False(found.TryGetProperty("issuer", out _));
        using var vehicle = await WriteVehicleAsync(owner, HttpMethod.Post, "/api/v1/vehicles",
            new { manufacturerName = "Fictional", modelName = "Coupe", color = "Blue", notes = "Fictional private note" }, ownerCsrf);
        Assert.Equal(HttpStatusCode.Created, vehicle.StatusCode);
        var vehicleId = (await vehicle.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
        var route = $"/api/v1/vehicles/{vehicleId}";
        using (var period = await WriteVehicleAsync(owner, HttpMethod.Post, route + "/ownership-periods",
            new { from = new { year = 2020 }, status = "Current", type = "Ownership" }, ownerCsrf))
            Assert.Equal(HttpStatusCode.Created, period.StatusCode);
        const string invitations = "/api/v1/sharing/invitations";
        using var unprotected = await owner.PostAsJsonAsync(invitations, new { vehicleId, recipientId }, CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, unprotected.StatusCode);
        using var sent = await WriteVehicleAsync(owner, HttpMethod.Post, invitations, new { vehicleId, recipientId }, ownerCsrf);
        Assert.Equal(HttpStatusCode.Created, sent.StatusCode);
        var id = (await sent.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
        var pending = Assert.Single((await recipient.GetFromJsonAsync<JsonElement>(invitations, CancellationToken)).GetProperty("invitations").EnumerateArray());
        Assert.Equal("Pending", pending.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, pending.GetProperty("vehicleId").ValueKind);
        Assert.DoesNotContain("Fictional private note", pending.GetRawText());
        Assert.Empty((await foreign.GetFromJsonAsync<JsonElement>(invitations, CancellationToken)).GetProperty("invitations").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await recipient.GetAsync(route, CancellationToken)).StatusCode);
        using var denied = await WriteVehicleAsync(foreign, HttpMethod.Post, $"{invitations}/{id}/accept", null, foreignCsrf);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var key = await WriteVehicleAsync(recipient, HttpMethod.Post, "/api/v1/me/api-keys", new { name = "Fixture" }, recipientCsrf);
        Assert.Equal(HttpStatusCode.Created, key.StatusCode);
        var secret = (await key.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("secret").GetString();
        using var bearer = CreateBrowserClient(host);
        bearer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        using var accepted = await bearer.PostAsync($"{invitations}/{id}/accept", null, CancellationToken);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var personalId = (await accepted.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("vehicleId").GetGuid();
        Assert.NotEqual(vehicleId, personalId);
        var access = await bearer.GetFromJsonAsync<JsonElement>($"/api/v1/vehicles/{personalId}", CancellationToken);
        Assert.Equal(JsonValueKind.Null, access.GetProperty("notes").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await bearer.GetAsync(route, CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await foreign.GetAsync($"/api/v1/vehicles/{personalId}", CancellationToken)).StatusCode);
        var owners = await bearer.GetFromJsonAsync<JsonElement>($"/api/v1/vehicles/{personalId}/owners", CancellationToken);
        Assert.Equal(2, owners.GetProperty("owners").GetArrayLength());
        using var repeated = await bearer.PostAsync($"{invitations}/{id}/accept", null, CancellationToken);
        Assert.Equal(personalId, (await repeated.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("vehicleId").GetGuid());
        var today = DateOnly.Parse((await GetMeAsync(bearer)).GetProperty("today").GetString()!);
        var date = new { year = today.Year, month = today.Month, day = today.Day };
        clock.Advance(TimeSpan.FromDays(2));
        var endRoute = $"/api/v1/vehicles/{personalId}/ownership/end";
        using (var missing = await bearer.PostAsJsonAsync(endRoute, new { date }, CancellationToken))
        {
            Assert.Equal(HttpStatusCode.Conflict, missing.StatusCode);
            Assert.Equal("shared_ownership_historical_confirmation_required", (await missing.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString());
        }
        using (var ended = await bearer.PostAsJsonAsync(endRoute, new { date, confirmHistoricalProfile = false }, CancellationToken))
            Assert.Equal(HttpStatusCode.NoContent, ended.StatusCode);
        var frozen = await bearer.GetFromJsonAsync<JsonElement>($"/api/v1/vehicles/{personalId}", CancellationToken);
        Assert.True(frozen.GetProperty("isReadOnly").GetBoolean());
        Assert.Equal(JsonValueKind.Null, frozen.GetProperty("color").ValueKind);
    }
}
