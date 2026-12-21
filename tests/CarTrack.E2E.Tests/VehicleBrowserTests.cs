using Microsoft.Playwright;
using System.Text.Json;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace CarTrack.E2E.Tests;

public sealed class VehicleBrowserTests(BrowserFixture fixture) : IClassFixture<BrowserFixture>
{
    [Fact]
    public async Task ProductionSpaDeliversStandaloneManifestAndBrandIcons()
    {
        await using var host = await fixture.StartHostAsync(TestContext.Current.CancellationToken);
        await using var context = await fixture.OpenBrowserAsync(mobile: true);
        var page = await context.NewPageAsync();
        await page.GotoAsync(fixture.Origin);
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Sign in", Exact = true })).ToBeVisibleAsync();
        var manifestUrl = await page.Locator("link[rel=manifest]").GetAttributeAsync("href");
        var manifestResponse = await page.APIRequest.GetAsync(fixture.Origin + manifestUrl);
        Assert.Equal(200, manifestResponse.Status);
        Assert.Contains("application/manifest+json", manifestResponse.Headers["content-type"]);
        using var manifest = JsonDocument.Parse(await manifestResponse.TextAsync());
        Assert.Equal("CarTrack", manifest.RootElement.GetProperty("name").GetString());
        Assert.Equal("standalone", manifest.RootElement.GetProperty("display").GetString());
        Assert.Equal("/", manifest.RootElement.GetProperty("scope").GetString());
        Assert.Equal("/", manifest.RootElement.GetProperty("start_url").GetString());
        Assert.Equal(new[] { "192x192", "512x512" }, manifest.RootElement.GetProperty("icons").EnumerateArray().Select(icon => icon.GetProperty("sizes").GetString()));
        foreach (var icon in manifest.RootElement.GetProperty("icons").EnumerateArray())
        {
            var response = await page.APIRequest.GetAsync(fixture.Origin + icon.GetProperty("src").GetString());
            Assert.Equal(200, response.Status);
            Assert.Contains("image/png", response.Headers["content-type"]);
        }
        var touchIcon = await page.Locator("link[rel=apple-touch-icon]").GetAttributeAsync("href");
        var touchIconResponse = await page.APIRequest.GetAsync(fixture.Origin + touchIcon);
        Assert.Equal(200, touchIconResponse.Status);
        Assert.Contains("image/png", touchIconResponse.Headers["content-type"]);
        await Expect(page.Locator("header img")).ToBeVisibleAsync();
        Assert.True(await page.Locator("header img").EvaluateAsync<bool>("img => img.complete && img.naturalWidth > 0"));
        await AssertNoHorizontalOverflowAsync(page);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PrivateVehicleHistoryWorksInDesktopAndMobileChromium(bool mobile)
    {
        await using var host = await fixture.StartHostAsync(TestContext.Current.CancellationToken);
        await using var context = await fixture.OpenBrowserAsync(mobile);
        var page = await context.NewPageAsync();
        page.SetDefaultTimeout(15_000);
        await LoginAsync(page, "basic");

        var nav = page.GetByRole(AriaRole.Navigation, new() { Name = mobile ? "Mobile navigation" : "Main navigation", Exact = true });
        await Expect(nav).ToBeVisibleAsync();
        await AssertNoHorizontalOverflowAsync(page);
        if (!mobile)
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "Collapse sidebar", Exact = true }).ClickAsync();
            await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Expand sidebar", Exact = true })).ToBeVisibleAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Expand sidebar", Exact = true }).ClickAsync();
        }

        await page.GotoAsync(fixture.Origin + "/capture");
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true });
        await save.ClickAsync();
        await Expect(page.GetByRole(AriaRole.Alert).Filter(new() { HasText = "Manufacturer and model" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Manufacturer", Exact = true }).FillAsync("Example");
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Model", Exact = true }).FillAsync("Chromium fixture");
        await FillDateAsync(page.Locator("body"), "Date", 2022, 1, 2);
        await page.GetByRole(AriaRole.Spinbutton, new() { Name = "Manual distance (km)", Exact = true }).FillAsync("12");
        await save.FocusAsync();
        await save.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Example Chromium fixture", Exact = true })).ToBeVisibleAsync();
        var vehicleUrl = page.Url;
        var vehicleId = new Uri(vehicleUrl).Segments.Last();
        await Expect(page.GetByText("12 km", new() { Exact = true })).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Link, new() { Name = "Record a drive", Exact = true }).ClickAsync();
        await FillDateAsync(page.Locator("body"), "Date", 2022, 1, 3);
        await page.GetByRole(AriaRole.Spinbutton, new() { Name = "Manual distance (km)", Exact = true }).FillAsync("8");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Example Chromium fixture", Exact = true })).ToBeVisibleAsync();
        Assert.Equal(vehicleUrl, page.Url);
        await Expect(page.GetByText("8 km", new() { Exact = true })).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Record ownership", Exact = true }).ClickAsync();
        var ownership = page.GetByRole(AriaRole.Dialog, new() { Name = "Record ownership" });
        await Expect(ownership).ToBeVisibleAsync();
        Assert.True(await ownership.EvaluateAsync<bool>("dialog => dialog.contains(document.activeElement)"));
        await FillDateAsync(ownership, "From", 2022, 1, 1);
        await ownership.GetByRole(AriaRole.Combobox, new() { Name = "Ownership type", Exact = true }).SelectOptionAsync("Ownership");
        await ownership.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Expect(ownership).ToBeHiddenAsync();
        await page.GotoAsync(fixture.Origin + "/garage");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Example Chromium fixture" })).ToBeVisibleAsync();
        await AssertNoHorizontalOverflowAsync(page);
        await ScreenshotAsync(page, mobile ? "garage-mobile" : "garage-desktop");
        await page.GetByRole(AriaRole.Link).Filter(new() { HasText = "Example Chromium fixture" }).ClickAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Add plate assignment" }).ClickAsync();
        var plate = page.GetByRole(AriaRole.Dialog, new() { Name = "Add plate assignment" });
        await plate.GetByRole(AriaRole.Textbox, new() { Name = "License plate" }).FillAsync("ZZ-FX 101");
        await FillDateAsync(plate, "Valid from", 2022, 1, 1);
        await plate.GetByRole(AriaRole.Checkbox, new() { Name = "Primary plate" }).CheckAsync();
        await plate.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Expect(plate).ToBeHiddenAsync();
        await Expect(page.GetByText("DE · ZZ-FX 101")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Edit plate assignment" }).ClickAsync();
        var editedPlate = page.GetByRole(AriaRole.Dialog, new() { Name = "Edit plate assignment" });
        await FillDateAsync(editedPlate, "Valid until (optional)", 2022, 12, 31);
        await editedPlate.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Expect(editedPlate).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Add plate assignment" }).ClickAsync();
        await plate.GetByRole(AriaRole.Textbox, new() { Name = "License plate" }).FillAsync("ZZ-FX 102");
        await FillDateAsync(plate, "Valid from", 2023, 1, 1);
        await plate.GetByRole(AriaRole.Checkbox, new() { Name = "Primary plate" }).CheckAsync();
        await plate.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Expect(plate).ToBeHiddenAsync();
        await Expect(page.GetByText("DE · ZZ-FX 102")).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Edit ownership" }).ClickAsync();
        var sold = page.GetByRole(AriaRole.Dialog, new() { Name = "Edit ownership" });
        await sold.GetByRole(AriaRole.Combobox, new() { Name = "Ownership status", Exact = true }).SelectOptionAsync("Ended");
        await FillDateAsync(sold, "Until", 2024, 1, 1);
        await sold.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Expect(sold).ToBeHiddenAsync();
        foreach (var (kind, kilometers, year) in new[] { ("Takeover", "20000", 2022), ("Return", "50000", 2024) })
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "Add odometer reading" }).ClickAsync();
            var reading = page.GetByRole(AriaRole.Dialog, new() { Name = "Add odometer reading" });
            await reading.GetByRole(AriaRole.Spinbutton, new() { Name = "Odometer (km)" }).FillAsync(kilometers);
            await reading.GetByRole(AriaRole.Combobox, new() { Name = "Reading kind" }).SelectOptionAsync(kind);
            await FillDateAsync(reading, "Date", year, 1, 1);
            await reading.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
            await Expect(reading).ToBeHiddenAsync();
        }
        await page.GotoAsync(fixture.Origin + "/garage");
        await Expect(page.GetByText("No current vehicles in your garage.")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Former", Exact = true }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Example Chromium fixture" })).ToBeVisibleAsync();
        await page.GotoAsync(fixture.Origin + "/statistics");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Statistics", Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByText("20 km", new() { Exact = true }).First).ToBeVisibleAsync();
        await Expect(page.GetByText("30,000 km", new() { Exact = true }).First).ToBeVisibleAsync();
        await Expect(page.GetByText("≈ 15,000 km", new() { Exact = true }).First).ToBeVisibleAsync();
        await Expect(page.Locator("svg text").Filter(new() { HasText = "≈" }).First).ToBeVisibleAsync();
        await AssertNoHorizontalOverflowAsync(page);
        await ScreenshotAsync(page, mobile ? "statistics-mobile" : "statistics-desktop");
        await page.GetByRole(AriaRole.Spinbutton, new() { Name = "From year", Exact = true }).FillAsync("2023");
        await Expect(page.GetByText("20 km", new() { Exact = true }).First).ToBeHiddenAsync();
        await Expect(page.GetByText("≈ 15,000 km", new() { Exact = true }).First).ToBeVisibleAsync();

        await using var adminContext = await fixture.OpenBrowserAsync(mobile);
        var adminPage = await adminContext.NewPageAsync();
        await LoginAsync(adminPage, "administrator");
        await adminPage.GotoAsync(fixture.Origin + "/vehicles");
        await Expect(adminPage.GetByText("You have not recorded any vehicles yet.")).ToBeVisibleAsync();
        var denied = await adminContext.APIRequest.GetAsync($"{fixture.Origin}/api/v1/vehicles/{vehicleId}");
        Assert.Equal(404, denied.Status);
        await adminPage.GetByRole(AriaRole.Searchbox, new() { Name = "Global search" }).FillAsync("Chromium fixture");
        await Expect(adminPage.GetByText("Your vehicles", new() { Exact = true })).ToBeVisibleAsync();
        Assert.Equal(0, await adminPage.GetByText("Example Chromium fixture", new() { Exact = true }).CountAsync());

        if (!mobile)
        {
            // Return to a previously authorized capture page after a real account switch in this context.
            await page.GotoAsync(vehicleUrl);
            await page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Link, new() { Name = "Record a drive", Exact = true }).ClickAsync();
            await Expect(page.GetByText("Example Chromium fixture", new() { Exact = true })).ToBeVisibleAsync();
            Assert.True(await page.EvaluateAsync<bool>("() => !!history.state.usr.existingVehicleId && !history.state.usr.existingVehicle"));
            var captureHistoryLength = await page.EvaluateAsync<int>("() => history.length");
            await page.GetByRole(AriaRole.Button, new() { Name = "Sign out", Exact = true }).ClickAsync();
            var confirmLogout = page.Locator("[name=confirmLogout]");
            var signIn = page.GetByRole(AriaRole.Link, new() { Name = "Sign in", Exact = true });
            await Expect(confirmLogout.Or(signIn)).ToBeVisibleAsync();
            if (await confirmLogout.IsVisibleAsync()) await confirmLogout.ClickAsync();
            await Expect(signIn).ToBeVisibleAsync();
            await LoginAsync(page, "administrator");
            await page.GotoAsync(fixture.Origin + "/vehicles");
            await Expect(page.GetByText("You have not recorded any vehicles yet.")).ToBeVisibleAsync();
            var distance = captureHistoryLength - await page.EvaluateAsync<int>("() => history.length");
            Assert.True(distance < 0);
            await page.EvaluateAsync("distance => history.go(distance)", distance);
            await page.WaitForURLAsync(fixture.Origin + "/capture");
            await Expect(page.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
            await Expect(page.GetByText("Example Chromium fixture", new() { Exact = true })).ToHaveCountAsync(0);
        }
    }

    [Fact]
    public async Task ResponsiveViewsFollowSystemThemeAndAllowPersonalOverride()
    {
        await using var host = await fixture.StartHostAsync(TestContext.Current.CancellationToken);
        await using var context = await fixture.OpenBrowserAsync(false);
        var page = await context.NewPageAsync();
        page.SetDefaultTimeout(15_000);
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await LoginAsync(page, "basic");
        await page.GotoAsync(fixture.Origin + "/settings");
        var theme = page.GetByRole(AriaRole.Combobox, new() { Name = "Theme", Exact = true });
        await Expect(theme).ToHaveValueAsync("System");

        foreach (var (name, width, height) in new[] { ("desktop", 1440, 900), ("tablet", 820, 1180), ("mobile", 390, 844) })
        {
            await page.SetViewportSizeAsync(width, height);
            foreach (var dark in new[] { false, true })
            {
                await page.EmulateMediaAsync(new() { ColorScheme = dark ? ColorScheme.Dark : ColorScheme.Light });
                await AssertPaletteAsync(page, dark);
                await AssertNoHorizontalOverflowAsync(page);
                await ScreenshotAsync(page, $"settings-{name}-{(dark ? "dark" : "light")}");
            }
        }
        await theme.SelectOptionAsync("Light");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-theme", "light");
        await AssertPaletteAsync(page, false);
        await page.ReloadAsync();
        await Expect(theme).ToHaveValueAsync("Light");
        await AssertPaletteAsync(page, false);
        await theme.SelectOptionAsync("System");
        await Expect(page.Locator("html")).Not.ToHaveAttributeAsync("data-theme", "light");
        await AssertPaletteAsync(page, true);

        await page.GetByRole(AriaRole.Navigation, new() { Name = "Mobile navigation", Exact = true })
            .GetByRole(AriaRole.Link, new() { Name = "Record", Exact = true }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Manufacturer", Exact = true })).ToBeVisibleAsync();
        await AssertNoHorizontalOverflowAsync(page);
    }

    private static async Task AssertPaletteAsync(IPage page, bool dark)
    {
        var background = dark ? "#171b21" : "#f3f5f8";
        await page.WaitForFunctionAsync("color => getComputedStyle(document.documentElement).getPropertyValue('--color-base-200').trim() === color", background);
        // Check the actual theme color pair's WCAG relative luminance contrast.
        var contrast = await page.EvaluateAsync<double>("""
            () => {
              const style = getComputedStyle(document.documentElement);
              const luminance = name => {
                const value = style.getPropertyValue(name).trim().slice(1);
                const hex = value.length === 3 ? [...value].map(c => c + c).join('') : value;
                const channels = [0, 2, 4].map(i => parseInt(hex.slice(i, i + 2), 16) / 255)
                    .map(c => c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4);
                return channels[0] * 0.2126 + channels[1] * 0.7152 + channels[2] * 0.0722;
              };
              const ratio = (foreground, background) => {
                const pair = [luminance(foreground), luminance(background)];
                return (Math.max(...pair) + 0.05) / (Math.min(...pair) + 0.05);
              };
              return Math.min(ratio('--color-base-content', '--color-base-200'),
                  ratio('--color-base-content', '--color-base-100'), ratio('--color-primary-content', '--color-primary'));
            }
            """);
        Assert.True(contrast >= 4.5, $"Text contrast was {contrast:F2}.");
    }

    private async Task LoginAsync(IPage page, string username)
    {
        await page.GotoAsync(fixture.Origin);
        await page.GetByRole(AriaRole.Link, new() { Name = "Sign in", Exact = true }).ClickAsync();
        // The first Keycloak login can include template compilation and JVM warmup on CI.
        await page.Locator("#username").FillAsync(username, new() { Timeout = 60_000 });
        await page.Locator("#password").FillAsync(fixture.UserPassword);
        await page.Locator("#kc-login").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Searchbox, new() { Name = "Global search", Exact = true }))
            .ToBeVisibleAsync(new() { Timeout = 60_000 });
    }

    private static async Task FillDateAsync(ILocator root, string label, int year, int month, int day)
    {
        await root.GetByRole(AriaRole.Spinbutton, new() { Name = label + " Year", Exact = true }).FillAsync(year.ToString());
        await root.GetByRole(AriaRole.Spinbutton, new() { Name = label + " Month", Exact = true }).FillAsync(month.ToString());
        await root.GetByRole(AriaRole.Spinbutton, new() { Name = label + " Day", Exact = true }).FillAsync(day.ToString());
    }

    private static async Task AssertNoHorizontalOverflowAsync(IPage page) =>
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= window.innerWidth + 1"));

    private static async Task ScreenshotAsync(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("CARTRACK_E2E_SCREENSHOTS") is not { Length: > 0 } directory) return;
        Directory.CreateDirectory(directory);
        await page.ScreenshotAsync(new() { Path = Path.Combine(directory, name + ".png"), FullPage = true, Animations = ScreenshotAnimations.Disabled });
    }
}
