using CarTrack.Domain.Users;
using CarTrack.Infrastructure.Persistence;
using CarTrack.Infrastructure.Persistence.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace CarTrack.E2E.Tests;

public sealed class ScalarBrowserTests(BrowserFixture fixture) : IClassFixture<BrowserFixture>
{
    [Fact]
    public async Task ScalarLoadsItsReferenceLocallyAndInteractiveBearerRequestWorks()
    {
        await using var host = await fixture.StartHostAsync(TestContext.Current.CancellationToken);
        CreatedApiKey created;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
            var user = CarTrackUser.Create("https://example.invalid", "scalar-fixture", "Fixture", DateTimeOffset.UtcNow);
            db.Users.Add(user);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            created = (await scope.ServiceProvider.GetRequiredService<PersonalApiKeyService>().CreateAsync(user.Id,
                "Scalar fixture", null, TestContext.Current.CancellationToken))!;
        }
        await using var context = await fixture.OpenBrowserAsync(mobile: false);
        var page = await context.NewPageAsync();
        var external = new List<string>();
        page.Request += (_, request) =>
        {
            if (Uri.TryCreate(request.Url, UriKind.Absolute, out var url) && url.Scheme is "http" or "https" &&
                url.GetLeftPart(UriPartial.Authority) != fixture.Origin) external.Add(url.Host);
        };
        await page.GotoAsync(fixture.Origin + "/scalar/v1");
        // This verifies the actual frontend script loaded the OpenAPI definition rather than only serving the HTML shell.
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "CarTrack API", Exact = true }).First).ToBeVisibleAsync(new() { Timeout = 20_000 });
        Assert.Empty(external);
        await page.GetByRole(AriaRole.Button, new() { Name = "Test Request (get /api/v1/me)", Exact = true }).ClickAsync();
        var client = page.GetByRole(AriaRole.Dialog, new() { Name = "API Client" });
        await client.GetByRole(AriaRole.Textbox, new() { Name = "Bearer Token" }).FillAsync(created.Secret);
        var response = await page.RunAndWaitForResponseAsync(async () =>
            await client.GetByRole(AriaRole.Button, new() { Name = "Send get request to " + fixture.Origin + "/api/v1/me", Exact = true }).ClickAsync(),
            result => result.Url == fixture.Origin + "/api/v1/me" && result.Request.Method == "GET");
        Assert.Equal(200, response.Status);
        Assert.Empty(external);
        Assert.False(await page.EvaluateAsync<bool>("secret => JSON.stringify(localStorage).includes(secret) || JSON.stringify(sessionStorage).includes(secret)", created.Secret));
        await page.ReloadAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "CarTrack API", Exact = true }).First).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Test Request (get /api/v1/me)", Exact = true }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Bearer Token" })).ToHaveValueAsync("");
    }
}
