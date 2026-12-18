using CarTrack.VehicleCatalog;
using CarTrack.VehicleCatalog.Providers.MeterApp;
using Microsoft.Extensions.Options;

namespace CarTrack.Api.Catalog;

internal static class CatalogRegistration
{
    private const string ClientName = "MeterAppGitHub";

    public static IServiceCollection AddCarTrackCatalog(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<CatalogSyncOptions>()
            .Bind(configuration.GetSection("CatalogSync"))
            .Validate(options => options.Interval > TimeSpan.Zero && options.HasValidRetryDelays(),
                "CatalogSync__Interval and the three CatalogSync__RetryDelays must be positive.")
            .Validate(options => options.LockRetryDelay > TimeSpan.Zero, "CatalogSync__LockRetryDelay must be positive.")
            .Validate(options => options.MaxRetirementPercent is >= 0 and <= 100,
                "CatalogSync__MaxRetirementPercent must be between 0 and 100.")
            .Validate(options => CatalogSyncOptions.IsValidRepository(options.Repository),
                "CatalogSync__Repository must be a GitHub owner/name pair.")
            .Validate(options => options.ConnectTimeout > TimeSpan.Zero && options.MetadataTimeout > TimeSpan.Zero &&
                options.DownloadTimeout > TimeSpan.Zero && options.ImportTimeout > TimeSpan.Zero,
                "CatalogSync timeouts must be positive.")
            .Validate(options => options.MaxArchiveBytes > 0 && options.MaxExtractedBytes > 0,
                "CatalogSync byte limits must be positive.")
            .ValidateOnStart();

        services.AddSingleton(provider => provider.GetRequiredService<IOptions<CatalogSyncOptions>>().Value);
        services.AddSingleton(provider => new CatalogSyncSchedule(
            provider.GetRequiredService<IOptions<CatalogSyncOptions>>().Value, provider.GetRequiredService<TimeProvider>()));

        services.AddHttpClient(ClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(provider => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                ConnectTimeout = provider.GetRequiredService<IOptions<CatalogSyncOptions>>().Value.ConnectTimeout,
            })
            // Release asset redirects can contain signed, temporary download URLs.
            .RemoveAllLoggers();

        services.AddScoped(provider =>
        {
            var options = provider.GetRequiredService<IOptions<CatalogSyncOptions>>().Value;
            return new MeterAppReleaseClient(provider.GetRequiredService<IHttpClientFactory>().CreateClient(ClientName),
                options.Repository, options.GitHubToken, provider.GetRequiredService<TimeProvider>());
        });
        services.AddScoped(provider => new MeterAppSnapshotLoader(provider.GetRequiredService<MeterAppReleaseClient>(),
            provider.GetRequiredService<IOptions<CatalogSyncOptions>>().Value));
        services.AddScoped<ICatalogSnapshotProvider, MeterAppCatalogSnapshotProvider>();
        services.AddScoped<CatalogImportJob>();
        services.AddSingleton<CatalogSyncCoordinator>();
        return services;
    }

}
