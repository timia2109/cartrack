using System.Net;
using System.Net.Sockets;
using CarTrack.IntegrationTests;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Xunit;

namespace CarTrack.E2E.Tests;

public sealed class BrowserFixture : IAsyncLifetime
{
    private readonly PostgresFixture postgres = new();
    private readonly KeycloakFixture keycloak;
    private readonly int port;
    private IPlaywright playwright = null!;
    private IBrowser browser = null!;
    public string Origin => $"http://127.0.0.1:{port}";
    public string UserPassword => keycloak.UserPassword;

    public BrowserFixture()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        port = ((IPEndPoint)listener.LocalEndpoint).Port;
        keycloak = new KeycloakFixture(Origin);
    }

    public async ValueTask InitializeAsync()
    {
        await postgres.InitializeAsync();
        await keycloak.InitializeAsync();
        playwright = await Playwright.CreateAsync();
        browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
    }

    public async Task<WebApplicationFactory<Program>> StartHostAsync(CancellationToken cancellationToken)
    {
        var connectionString = await postgres.CreateDatabaseAsync(cancellationToken);
        var host = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseEnvironment("Development")
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:CarTrack"] = connectionString,
                ["CatalogSync:Enabled"] = "false",
                ["Authentication:Authority"] = keycloak.Authority,
                ["Authentication:ClientId"] = KeycloakFixture.ClientId,
                ["Authentication:ClientSecret"] = keycloak.ClientSecret,
                ["App:PublicUrl"] = Origin,
            }))
            .ConfigureServices(services =>
            {
                services.Configure<OpenIdConnectOptions>("Keycloak", options => options.BackchannelHttpHandler = keycloak.CreateHandler());
                services.AddHttpClient("KeycloakTokenEndpoint").ConfigurePrimaryHttpMessageHandler(keycloak.CreateHandler);
            }));
        host.UseKestrel(options => options.Listen(IPAddress.Loopback, port));
        using var client = host.CreateClient();
        using var ready = await client.GetAsync($"{Origin}/health/ready", cancellationToken);
        ready.EnsureSuccessStatusCode();
        return host;
    }

    public Task<IBrowserContext> OpenBrowserAsync(bool mobile) => browser.NewContextAsync(new()
    {
        Locale = "en-US",
        IgnoreHTTPSErrors = true, // Only the disposable Keycloak fixture uses a self-signed certificate.
        ViewportSize = mobile ? new ViewportSize { Width = 390, Height = 844 } : new ViewportSize { Width = 1440, Height = 900 },
        IsMobile = mobile,
        HasTouch = mobile,
        DeviceScaleFactor = 1,
    });

    public async ValueTask DisposeAsync()
    {
        if (browser is not null) await browser.DisposeAsync();
        playwright?.Dispose();
        await keycloak.DisposeAsync();
        await postgres.DisposeAsync();
    }
}
