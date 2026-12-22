using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CarTrack.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CarTrack.Api.Tests;

public sealed partial class KeycloakAuthenticationTests
{
    [Fact]
    public async Task PersonalKeysUseLocalIdentityAndCannotManageKeysOrAdminOperations()
    {
        const string keys = "/api/v1/me/api-keys";
        var database = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        await using var host = CreateHost(database, clock);
        using var owner = CreateBrowserClient(host);
        using var admin = CreateBrowserClient(host);
        using var ownerLogin = await LoginAsync(owner, "basic");
        using var adminLogin = await LoginAsync(admin, "administrator");
        var ownerId = (await GetMeAsync(owner)).GetProperty("id").GetGuid();
        var csrf = (await owner.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;
        var adminCsrf = (await admin.GetFromJsonAsync<JsonElement>("/auth/csrf", CancellationToken)).GetProperty("requestToken").GetString()!;

        async Task<(Guid Id, string Secret)> Create(HttpClient browser, string token, DateTimeOffset? expiresAt = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, keys) { Content = JsonContent.Create(new { name = "Fixture", expiresAt }) };
            request.Headers.Add("X-CSRF-TOKEN", token);
            using var response = await browser.SendAsync(request, CancellationToken);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            var data = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
            return (data.GetProperty("key").GetProperty("id").GetGuid(), data.GetProperty("secret").GetString()!);
        }
        using var unprotected = await owner.PostAsJsonAsync(keys, new { name = "Fixture" }, CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, unprotected.StatusCode);
        var first = await Create(owner, csrf);
        var expired = await Create(owner, csrf, clock.GetUtcNow().AddMinutes(1));
        var adminKey = await Create(admin, adminCsrf);
        Assert.NotEqual(first.Secret, expired.Secret);
        var listing = await owner.GetStringAsync(keys, CancellationToken);
        Assert.DoesNotContain(first.Secret, listing);
        Assert.DoesNotContain(adminKey.Id.ToString(), listing);
        await using (var connection = new NpgsqlConnection(database))
        {
            await connection.OpenAsync(CancellationToken);
            await using var command = new NpgsqlCommand("SELECT \"SecretHash\" FROM public.\"PersonalApiKeys\" WHERE \"Id\" = @id", connection);
            command.Parameters.AddWithValue("id", first.Id);
            var hash = Assert.IsType<string>(await command.ExecuteScalarAsync(CancellationToken));
            Assert.Equal(64, hash.Length);
            Assert.NotEqual(first.Secret, hash);
        }
        using var bearer = CreateBrowserClient(host);
        bearer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", first.Secret);
        var me = await GetMeAsync(bearer);
        Assert.Equal(ownerId, me.GetProperty("id").GetGuid());
        Assert.False(me.GetProperty("isAdmin").GetBoolean());
        using var createdVehicle = await WriteVehicleAsync(owner, HttpMethod.Post, "/api/v1/vehicles", new { manufacturerName = "Example", modelName = "Fixture" }, csrf);
        Assert.Equal(HttpStatusCode.Created, createdVehicle.StatusCode);
        var vehicleId = (await createdVehicle.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await bearer.GetAsync($"/api/v1/vehicles/{vehicleId}", CancellationToken)).StatusCode);
        using (var write = await SetLanguageAsync(bearer, "de", null)) Assert.Equal(HttpStatusCode.NoContent, write.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bearer.GetAsync(keys, CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bearer.GetAsync("/auth/csrf", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bearer.GetAsync("/api/v1/admin/status", CancellationToken)).StatusCode);
        bearer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminKey.Secret);
        Assert.False((await GetMeAsync(bearer)).GetProperty("isAdmin").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await bearer.GetAsync($"/api/v1/vehicles/{vehicleId}", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bearer.GetAsync("/api/v1/admin/status", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bearer.GetAsync(keys, CancellationToken)).StatusCode);
        owner.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid");
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.GetAsync("/api/v1/me", CancellationToken)).StatusCode);
        owner.DefaultRequestHeaders.Authorization = null;
        bearer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", expired.Secret);
        clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(HttpStatusCode.Unauthorized, (await bearer.GetAsync("/api/v1/me", CancellationToken)).StatusCode);

        async Task<HttpStatusCode> Revoke(HttpClient browser, string token, Guid id)
        {
            using var request = new HttpRequestMessage(HttpMethod.Delete, $"{keys}/{id}");
            request.Headers.Add("X-CSRF-TOKEN", token);
            using var response = await browser.SendAsync(request, CancellationToken);
            return response.StatusCode;
        }
        Assert.Equal(HttpStatusCode.NotFound, await Revoke(admin, adminCsrf, first.Id));
        bearer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", first.Secret);
        await keycloak.SetEnabledAsync("basic", false, CancellationToken);
        try
        {
            Assert.Equal(ownerId, (await GetMeAsync(bearer)).GetProperty("id").GetGuid());
        }
        finally { await keycloak.SetEnabledAsync("basic", true, CancellationToken); }
        var revocations = await Task.WhenAll(Revoke(owner, csrf, first.Id), Revoke(owner, csrf, first.Id));
        Assert.All(revocations, result => Assert.Equal(HttpStatusCode.NoContent, result));
        Assert.Equal(HttpStatusCode.Unauthorized, (await bearer.GetAsync("/api/v1/me", CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task ProductionReferenceAndOpenApiArePublicAndDocumentBearerAndBrowserPolicies()
    {
        var database = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CreateHost(database, new TestClock()).WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var anonymous = CreateBrowserClient(host);
        var document = await anonymous.GetFromJsonAsync<JsonElement>("/openapi/v1.json", CancellationToken);
        var schemes = document.GetProperty("components").GetProperty("securitySchemes");
        Assert.Equal("bearer", schemes.GetProperty("personalKey").GetProperty("scheme").GetString());
        Assert.Equal("cookie", schemes.GetProperty("browserSession").GetProperty("in").GetString());
        var paths = document.GetProperty("paths");
        var personal = paths.GetProperty("/api/v1/me").GetProperty("get").GetProperty("security");
        Assert.Contains(personal.EnumerateArray(), choice => choice.TryGetProperty("personalKey", out _));
        var management = paths.GetProperty("/api/v1/me/api-keys").GetProperty("post").GetProperty("security");
        Assert.DoesNotContain(management.EnumerateArray(), choice => choice.TryGetProperty("personalKey", out _));
        Assert.Contains(management.EnumerateArray(), choice => choice.TryGetProperty("csrf", out _));
        using var scalar = await anonymous.GetAsync("/scalar/v1", CancellationToken);
        Assert.Equal(HttpStatusCode.OK, scalar.StatusCode);
        var html = await scalar.Content.ReadAsStringAsync(CancellationToken);
        Assert.Contains("CarTrack API", html);
        Assert.DoesNotContain("cdn.jsdelivr.net", html);
        Assert.Contains("connect-src 'self'", scalar.Headers.GetValues("Content-Security-Policy").Single());
        var vehicle = paths.GetProperty("/api/v1/vehicles/{id}");
        Assert.Contains(vehicle.GetProperty("put").GetProperty("parameters").EnumerateArray(), header => header.GetProperty("name").GetString() == "If-Match" && header.GetProperty("required").GetBoolean());
        Assert.True(vehicle.GetProperty("get").GetProperty("responses").GetProperty("200").GetProperty("headers").TryGetProperty("ETag", out _));
        Assert.True(vehicle.GetProperty("get").GetProperty("responses").GetProperty("200").GetProperty("content").GetProperty("application/json").TryGetProperty("schema", out _));
        var export = paths.GetProperty("/api/v1/vehicles/{id}/profile-export").GetProperty("get");
        Assert.Equal("binary", export.GetProperty("responses").GetProperty("200").GetProperty("content")
            .GetProperty("application/zip").GetProperty("schema").GetProperty("format").GetString());
        var import = paths.GetProperty("/api/v1/vehicles/profile-import").GetProperty("post");
        Assert.Equal("binary", import.GetProperty("requestBody").GetProperty("content").GetProperty("application/zip")
            .GetProperty("schema").GetProperty("format").GetString());
        Assert.Contains(import.GetProperty("security").EnumerateArray(), choice => choice.TryGetProperty("personalKey", out _));
        Assert.True(import.GetProperty("responses").TryGetProperty("409", out _));
        Assert.True(import.GetProperty("responses").TryGetProperty("413", out _));
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/openapi/missing.json", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/me", CancellationToken)).StatusCode);
    }
}
