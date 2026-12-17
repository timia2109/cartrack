using CarTrack.VehicleCatalog.Providers.MeterApp;
using Microsoft.Extensions.Options;

namespace CarTrack.Api.Catalog;

internal static class MeterAppHttpRegistration
{
    private const string ClientName = "MeterAppGitHub";

    public static IServiceCollection AddMeterAppHttp(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<MeterAppHttpOptions>()
            .Bind(configuration.GetSection("CatalogSync"))
            .Validate(options => options.ConnectTimeout > TimeSpan.Zero, "CatalogSync__ConnectTimeout must be positive.")
            .ValidateOnStart();

        services.AddHttpClient(ClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(provider => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                ConnectTimeout = provider.GetRequiredService<IOptions<MeterAppHttpOptions>>().Value.ConnectTimeout,
            })
            // Release asset redirects can contain signed, temporary download URLs.
            .RemoveAllLoggers();

        services.AddScoped(provider =>
        {
            var options = provider.GetRequiredService<IOptions<MeterAppHttpOptions>>().Value;
            return new MeterAppReleaseClient(provider.GetRequiredService<IHttpClientFactory>().CreateClient(ClientName),
                options.Repository, options.GitHubToken, provider.GetRequiredService<TimeProvider>());
        });
        return services;
    }

    private sealed class MeterAppHttpOptions
    {
        public string Repository { get; set; } = "MeterApp/vehicle-db";
        public string? GitHubToken { get; set; }
        public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(15);
    }
}
