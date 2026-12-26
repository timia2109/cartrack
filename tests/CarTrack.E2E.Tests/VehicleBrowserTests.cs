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

    [Fact]
    public async Task OwnershipInvitationCanBeAcceptedAcrossDesktopAndMobileAccounts()
    {
        await using var host = await fixture.StartHostAsync(TestContext.Current.CancellationToken);
        await using var ownerContext = await fixture.OpenBrowserAsync(mobile: false);
        await using var recipientContext = await fixture.OpenBrowserAsync(mobile: true);
        var owner = await ownerContext.NewPageAsync();
        var recipient = await recipientContext.NewPageAsync();
        await LoginAsync(owner, "basic");
        await LoginAsync(recipient, "parallel-user"); // Provision the recipient through the normal OIDC login.
        await owner.GotoAsync(fixture.Origin + "/capture");
        await owner.GetByRole(AriaRole.Textbox, new() { Name = "Manufacturer", Exact = true }).FillAsync("Fictional");
        await owner.GetByRole(AriaRole.Textbox, new() { Name = "Model", Exact = true }).FillAsync("Sharing fixture");
        await owner.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Expect(owner.GetByRole(AriaRole.Heading, new() { Name = "Fictional Sharing fixture" })).ToBeVisibleAsync();
        var originalRoute = owner.Url;
        await owner.GetByRole(AriaRole.Button, new() { Name = "Record ownership", Exact = true }).ClickAsync();
        var ownership = owner.GetByRole(AriaRole.Dialog, new() { Name = "Record ownership" });
        await FillDateAsync(ownership, "From", 2021, 1, 1);
        await ownership.GetByRole(AriaRole.Combobox, new() { Name = "Ownership type", Exact = true }).SelectOptionAsync("Ownership");
        await ownership.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Expect(ownership).ToBeHiddenAsync();
        await owner.GetByRole(AriaRole.Button, new() { Name = "Invite a co-owner", Exact = true }).ClickAsync();
        var invitation = owner.GetByRole(AriaRole.Dialog, new() { Name = "Invite a co-owner" });
        await invitation.GetByRole(AriaRole.Searchbox, new() { Name = "Search name or username" }).FillAsync("parallel-user");
        await invitation.GetByRole(AriaRole.Radio).CheckAsync();
        await invitation.GetByRole(AriaRole.Button, new() { Name = "Send invitation" }).ClickAsync();
        await Expect(invitation.GetByText("Invitation sent.")).ToBeVisibleAsync();
        await recipient.GetByRole(AriaRole.Combobox, new() { Name = "Language", Exact = true }).SelectOptionAsync("de");
        await Expect(recipient.Locator("html")).ToHaveAttributeAsync("lang", "de");
        await recipient.GotoAsync(fixture.Origin + "/invitations");
        await Expect(recipient.GetByRole(AriaRole.Heading, new() { Name = "Fictional Sharing fixture" })).ToBeVisibleAsync();
        await Expect(recipient.GetByRole(AriaRole.Link, new() { Name = "Fahrzeug öffnen" })).ToHaveCountAsync(0);
        await recipient.GetByRole(AriaRole.Button, new() { Name = "Annehmen", Exact = true }).ClickAsync();
        await Expect(recipient.GetByText("Angenommen", new() { Exact = true })).ToBeVisibleAsync();
        await recipient.GetByRole(AriaRole.Link, new() { Name = "Fahrzeug öffnen" }).ClickAsync();
        await Expect(recipient.GetByRole(AriaRole.Heading, new() { Name = "Fictional Sharing fixture" })).ToBeVisibleAsync();
        Assert.NotEqual(originalRoute, recipient.Url);
        await Expect(recipient.GetByRole(AriaRole.Heading, new() { Name = "Aktuelle Besitzer" })).ToBeVisibleAsync();
        await AssertNoHorizontalOverflowAsync(recipient);
        await ScreenshotAsync(recipient, "shared-garage-mobile");

        await recipient.GetByRole(AriaRole.Button, new() { Name = "Fahrzeugmesswert erfassen" }).ClickAsync();
        var measurement = recipient.GetByRole(AriaRole.Dialog, new() { Name = "Fahrzeugmesswert erfassen" });
        await measurement.GetByRole(AriaRole.Spinbutton, new() { Name = "Kilometerstand (km)" }).FillAsync("12345");
        await measurement.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();
        await Expect(measurement).ToBeHiddenAsync();
        await owner.GotoAsync(originalRoute);
        await Expect(owner.GetByText("12,345 km", new() { Exact = true }).First).ToBeVisibleAsync();

        await recipient.GetByRole(AriaRole.Button, new() { Name = "Meinen Besitz beenden" }).ClickAsync();
        var end = recipient.GetByRole(AriaRole.Dialog, new() { Name = "Meinen Besitz beenden" });
        await end.GetByRole(AriaRole.Button, new() { Name = "Meinen Besitz beenden" }).ClickAsync();
        await Expect(end).ToBeHiddenAsync();
        await Expect(recipient.GetByText("Historisches Fahrzeugprofil", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(recipient.GetByRole(AriaRole.Button, new() { Name = "Fahrzeugmesswert erfassen" })).ToHaveCountAsync(0);
        await owner.ReloadAsync();
        await owner.GetByRole(AriaRole.Button, new() { Name = "Edit profile" }).ClickAsync();
        var profile = owner.GetByRole(AriaRole.Dialog, new() { Name = "Edit profile" });
        await profile.GetByRole(AriaRole.Textbox, new() { Name = "Color", Exact = true }).FillAsync("Fictional blue");
        await profile.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Expect(profile).ToBeHiddenAsync();
        await Expect(owner.GetByText("Fictional blue", new() { Exact = true })).ToBeVisibleAsync();
        await recipient.ReloadAsync();
        await Expect(recipient.GetByText("Historisches Fahrzeugprofil", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(recipient.GetByText("Fictional blue", new() { Exact = true })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task DriveInvitationTransfersPersonalHistoryWithoutGrantingTheOriginalVehicle()
    {
        await using var host = await fixture.StartHostAsync(TestContext.Current.CancellationToken);
        await using var ownerContext = await fixture.OpenBrowserAsync(mobile: false);
        await using var driverContext = await fixture.OpenBrowserAsync(mobile: true);
        var owner = await ownerContext.NewPageAsync();
        var driver = await driverContext.NewPageAsync();
        await LoginAsync(owner, "basic");
        await LoginAsync(driver, "parallel-user");
        await owner.GotoAsync(fixture.Origin + "/capture");
        await owner.GetByRole(AriaRole.Textbox, new() { Name = "Manufacturer", Exact = true }).FillAsync("Fictional");
        await owner.GetByRole(AriaRole.Textbox, new() { Name = "Model", Exact = true }).FillAsync("Drive fixture");
        await FillDateAsync(owner.Locator("body"), "Date", 2021, 1, 2);
        await owner.GetByRole(AriaRole.Spinbutton, new() { Name = "Manual distance (km)", Exact = true }).FillAsync("23");
        await owner.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Expect(owner.GetByRole(AriaRole.Heading, new() { Name = "Fictional Drive fixture" })).ToBeVisibleAsync();
        var originalRoute = owner.Url;
        await owner.GetByRole(AriaRole.Button, new() { Name = "Propose another driver", Exact = true }).ClickAsync();
        var proposal = owner.GetByRole(AriaRole.Dialog, new() { Name = "Propose another driver" });
        await proposal.GetByRole(AriaRole.Searchbox, new() { Name = "Search name or username" }).FillAsync("parallel-user");
        await proposal.GetByRole(AriaRole.Radio).CheckAsync();
        await proposal.GetByRole(AriaRole.Button, new() { Name = "Send invitation" }).ClickAsync();
        await Expect(proposal.GetByText("Invitation sent.")).ToBeVisibleAsync();
        await driver.GotoAsync(fixture.Origin + "/invitations");
        await Expect(driver.GetByRole(AriaRole.Heading, new() { Name = "Fictional Drive fixture" })).ToBeVisibleAsync();
        await driver.GetByRole(AriaRole.Button, new() { Name = "Accept", Exact = true }).ClickAsync();
        await Expect(driver.GetByText("Accepted", new() { Exact = true })).ToBeVisibleAsync();
        await driver.GetByRole(AriaRole.Link, new() { Name = "Open vehicle" }).ClickAsync();
        await Expect(driver.GetByText("Historical vehicle profile", new() { Exact = true })).ToBeVisibleAsync();
        Assert.NotEqual(originalRoute, driver.Url);
        await Expect(driver.GetByRole(AriaRole.Button, new() { Name = "Edit drive", Exact = true })).ToBeVisibleAsync();
        await Expect(driver.GetByRole(AriaRole.Button, new() { Name = "Edit profile", Exact = true })).ToHaveCountAsync(0);
        await driver.GotoAsync(fixture.Origin + "/history");
        await Expect(driver.GetByRole(AriaRole.Heading, new() { Name = "Fictional Drive fixture" })).ToBeVisibleAsync();
        await owner.GotoAsync(originalRoute);
        await Expect(owner.GetByText("Driver:", new() { Exact = false })).ToBeVisibleAsync();
        await Expect(owner.GetByRole(AriaRole.Button, new() { Name = "Edit drive", Exact = true })).ToHaveCountAsync(0);
        await AssertNoHorizontalOverflowAsync(driver);
    }

    [Fact]
    public async Task ProfileArchiveDownloadsAndImportsThroughTheBrowser()
    {
        await using var host = await fixture.StartHostAsync(TestContext.Current.CancellationToken);
        await using var ownerContext = await fixture.OpenBrowserAsync(mobile: false);
        await using var recipientContext = await fixture.OpenBrowserAsync(mobile: true);
        var owner = await ownerContext.NewPageAsync();
        var recipient = await recipientContext.NewPageAsync();
        await LoginAsync(owner, "basic");
        await LoginAsync(recipient, "parallel-user");
        await owner.GotoAsync(fixture.Origin + "/capture");
        await owner.GetByRole(AriaRole.Textbox, new() { Name = "Manufacturer", Exact = true }).FillAsync("Fictional");
        await owner.GetByRole(AriaRole.Textbox, new() { Name = "Model", Exact = true }).FillAsync("Portable fixture");
        await owner.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Expect(owner.GetByRole(AriaRole.Heading, new() { Name = "Fictional Portable fixture" })).ToBeVisibleAsync();
        var originalRoute = owner.Url;
        await owner.GetByRole(AriaRole.Button, new() { Name = "Edit profile" }).ClickAsync();
        var profile = owner.GetByRole(AriaRole.Dialog, new() { Name = "Edit profile" });
        await profile.GetByRole(AriaRole.Textbox, new() { Name = "Color", Exact = true }).FillAsync("Fictional red");
        await profile.GetByRole(AriaRole.Textbox, new() { Name = "Notes", Exact = true }).FillAsync("Personal fictional note");
        await profile.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Expect(profile).ToBeHiddenAsync();
        await owner.GetByRole(AriaRole.Button, new() { Name = "Export vehicle profile" }).ClickAsync();
        var export = owner.GetByRole(AriaRole.Dialog, new() { Name = "Export vehicle profile" });
        await Expect(export.GetByRole(AriaRole.Checkbox, new() { Name = "Include VIN" })).Not.ToBeCheckedAsync();
        await Expect(export.GetByRole(AriaRole.Checkbox, new() { Name = "Include license plates" })).Not.ToBeCheckedAsync();
        var download = await owner.RunAndWaitForDownloadAsync(() => export.GetByRole(AriaRole.Button, new() { Name = "Download ZIP" }).ClickAsync());
        var archivePath = await download.PathAsync();
        Assert.Null(await download.FailureAsync());

        await recipient.GotoAsync(fixture.Origin + "/vehicles");
        await recipient.GetByRole(AriaRole.Button, new() { Name = "Import vehicle profile" }).ClickAsync();
        var import = recipient.GetByRole(AriaRole.Dialog, new() { Name = "Import vehicle profile" });
        await import.GetByLabel("ZIP archive").SetInputFilesAsync(archivePath);
        await import.GetByRole(AriaRole.Button, new() { Name = "Import vehicle profile" }).ClickAsync();
        await Expect(recipient.GetByRole(AriaRole.Heading, new() { Name = "Fictional Portable fixture" })).ToBeVisibleAsync();
        Assert.NotEqual(originalRoute, recipient.Url);
        await Expect(recipient.GetByText("Fictional red", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(recipient.GetByText("Personal fictional note", new() { Exact = true })).ToHaveCountAsync(0);
        await AssertNoHorizontalOverflowAsync(recipient);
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
            // Navigate by Chromium history entry so the document being replaced need not return from history.go().
            var session = await page.Context.NewCDPSessionAsync(page);
            var history = (await session.SendAsync("Page.getNavigationHistory"))!.Value;
            var capture = history.GetProperty("entries")[history.GetProperty("currentIndex").GetInt32()];
            Assert.Equal(fixture.Origin + "/capture", capture.GetProperty("url").GetString());
            await page.GetByRole(AriaRole.Button, new() { Name = "Sign out", Exact = true }).ClickAsync();
            var confirmLogout = page.Locator("[name=confirmLogout]");
            var signIn = page.GetByRole(AriaRole.Link, new() { Name = "Sign in", Exact = true });
            await Expect(confirmLogout.Or(signIn)).ToBeVisibleAsync();
            if (await confirmLogout.IsVisibleAsync()) await confirmLogout.ClickAsync();
            await Expect(signIn).ToBeVisibleAsync();
            await LoginAsync(page, "administrator");
            await page.GotoAsync(fixture.Origin + "/vehicles");
            await Expect(page.GetByText("You have not recorded any vehicles yet.")).ToBeVisibleAsync();
            await session.SendAsync("Page.navigateToHistoryEntry", new() { ["entryId"] = capture.GetProperty("id").GetInt32() });
            await page.WaitForURLAsync(fixture.Origin + "/capture");
            await session.DetachAsync();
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
