using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace CarTrack.IntegrationTests;

internal static class CarTrackTestHost
{
    public static WebApplicationFactory<Program> Create(string connectionString, string timeout = "00:00:10") =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:CarTrack"] = connectionString,
                    ["Database:MigrationLockTimeout"] = timeout,
                    ["CatalogSync:Enabled"] = "false",
                    ["Authentication:Authority"] = "https://identity.example.invalid/realms/fictional",
                    ["Authentication:ClientId"] = "cartrack-tests",
                    ["Authentication:ClientSecret"] = Guid.NewGuid().ToString("N"),
                    ["App:PublicUrl"] = "https://cartrack.example.invalid",
                })));
}
