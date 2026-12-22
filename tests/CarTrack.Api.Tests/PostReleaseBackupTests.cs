using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using Xunit;

namespace CarTrack.Api.Tests;

public sealed partial class KeycloakAuthenticationTests
{
    [Fact]
    public async Task RestoredBackupPreservesHistoricalVehicleAndRevokesRestoredCredentials()
    {
        var sourceConnection = await postgres.CreateDatabaseAsync(CancellationToken);
        var targetConnection = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        await using var sourceHost = CreateHost(sourceConnection, clock);
        using var owner = CreateBrowserClient(sourceHost);
        using var formerOwner = CreateBrowserClient(sourceHost);
        using var login = await LoginAsync(owner, "basic");
        using var formerLogin = await LoginAsync(formerOwner, "parallel-user");
        var formerIdentity = await GetMeAsync(formerOwner);
        var formerId = formerIdentity.GetProperty("id").GetGuid();
        var today = DateOnly.Parse(formerIdentity.GetProperty("today").GetString()!);
        var ownerCsrf = (await owner.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        var formerCsrf = (await formerOwner.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        using var created = await WriteVehicleAsync(owner, HttpMethod.Post, "/api/v1/vehicles", new { manufacturerName = "Example", modelName = "Backup", color = "Blue" }, ownerCsrf);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
        var liveRoute = $"/api/v1/vehicles/{id}";
        using (var period = await WriteVehicleAsync(owner, HttpMethod.Post, liveRoute + "/ownership-periods", new { from = new { year = 2020 }, status = "Current", type = "Ownership" }, ownerCsrf))
            Assert.Equal(HttpStatusCode.Created, period.StatusCode);
        const string invitations = "/api/v1/sharing/invitations";
        using var invite = await WriteVehicleAsync(owner, HttpMethod.Post, invitations, new { vehicleId = id, recipientId = formerId }, ownerCsrf);
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var inviteId = (await invite.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
        using var accepted = await WriteVehicleAsync(formerOwner, HttpMethod.Post, $"{invitations}/{inviteId}/accept", null, formerCsrf);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var historicalId = (await accepted.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("vehicleId").GetGuid();
        var historicalRoute = $"/api/v1/vehicles/{historicalId}";
        using (var ended = await WriteVehicleAsync(formerOwner, HttpMethod.Post, historicalRoute + "/ownership/end",
            new { date = new { year = today.Year, month = today.Month, day = today.Day } }, formerCsrf))
            Assert.Equal(HttpStatusCode.NoContent, ended.StatusCode);
        using var live = await owner.GetAsync(liveRoute, CancellationToken);
        using (var changed = await WriteVehicleAsync(owner, HttpMethod.Put, liveRoute,
            new { manufacturerName = "Example", modelName = "Backup", color = "Red" }, ownerCsrf, live.Headers.ETag!.Tag))
            Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var historical = await formerOwner.GetFromJsonAsync<JsonElement>(historicalRoute, CancellationToken);
        Assert.Equal("Blue", historical.GetProperty("color").GetString());

        const string keys = "/api/v1/me/api-keys";
        using var createdKey = await WriteVehicleAsync(formerOwner, HttpMethod.Post, keys, new { name = "Backup fixture" }, formerCsrf);
        var keyData = await createdKey.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var keyId = keyData.GetProperty("key").GetProperty("id").GetGuid();
        var secret = keyData.GetProperty("secret").GetString();
        using var bearerSource = CreateBrowserClient(sourceHost);
        bearerSource.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        Assert.Equal(HttpStatusCode.OK, (await bearerSource.GetAsync(historicalRoute, CancellationToken)).StatusCode);
        var session = SessionCookie(formerLogin.Callback).Split(';')[0];
        await postgres.BackupAndRestoreAsync(sourceConnection, targetConnection, CancellationToken);
        using (var revoked = await WriteVehicleAsync(formerOwner, HttpMethod.Delete, $"{keys}/{keyId}", null, formerCsrf))
            Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await bearerSource.GetAsync(historicalRoute, CancellationToken)).StatusCode);

        // The isolated target has the older valid key and sessions. Apply the documented restore rule before starting it.
        await using (var connection = new NpgsqlConnection(targetConnection))
        {
            await connection.OpenAsync(CancellationToken);
            await using var revoke = new NpgsqlCommand("UPDATE public.\"PersonalApiKeys\" SET \"RevokedAt\" = now() WHERE \"RevokedAt\" IS NULL", connection);
            Assert.Equal(1, await revoke.ExecuteNonQueryAsync(CancellationToken));
            await using var delete = new NpgsqlCommand("DELETE FROM public.\"UserSessions\"", connection);
            Assert.True(await delete.ExecuteNonQueryAsync(CancellationToken) >= 2);
        }
        await using var restoredHost = CreateHost(targetConnection, clock);
        using var restoredBearer = CreateBrowserClient(restoredHost);
        restoredBearer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        Assert.Equal(HttpStatusCode.Unauthorized, (await restoredBearer.GetAsync(historicalRoute, CancellationToken)).StatusCode);
        using var oldCookie = restoredHost.CreateClient(new() { BaseAddress = PublicOrigin, HandleCookies = false, AllowAutoRedirect = false });
        oldCookie.DefaultRequestHeaders.Add("Cookie", session);
        Assert.Equal(HttpStatusCode.Unauthorized, (await oldCookie.GetAsync(historicalRoute, CancellationToken)).StatusCode);
        using var fresh = CreateBrowserClient(restoredHost);
        using var freshLogin = await LoginAsync(fresh, "parallel-user");
        Assert.Equal(formerId, (await GetMeAsync(fresh)).GetProperty("id").GetGuid());
        var restoredHistorical = await fresh.GetFromJsonAsync<JsonElement>(historicalRoute, CancellationToken);
        Assert.Equal("Blue", restoredHistorical.GetProperty("color").GetString());
        Assert.Equal(historical.GetProperty("version").GetGuid(), restoredHistorical.GetProperty("version").GetGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await fresh.GetAsync(liveRoute, CancellationToken)).StatusCode);
        var restoredKeys = await fresh.GetFromJsonAsync<JsonElement>(keys, CancellationToken);
        Assert.NotEqual(JsonValueKind.Null, Assert.Single(restoredKeys.EnumerateArray()).GetProperty("revokedAt").ValueKind);
    }
}
