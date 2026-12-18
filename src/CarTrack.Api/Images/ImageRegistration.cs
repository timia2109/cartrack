using CarTrack.Application.Images;
using CarTrack.VehicleImages;
using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Options;

namespace CarTrack.Api.Images;

internal static class ImageRegistration
{
    public static IServiceCollection AddCarTrackImages(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<VehicleImageOptions>()
            .Bind(configuration.GetSection("VehicleImages"))
            .Validate(options => options.MaxUploadBytes is > 0 and <= 100_000_000 &&
                options.MaxImagesPerVehicle is > 0 and <= 1000 &&
                options.MaxEdgePixels is > 0 and <= 8192 &&
                options.ThumbnailMaxEdgePixels > 0 && options.ThumbnailMaxEdgePixels <= options.MaxEdgePixels &&
                options.MaxInputPixels is > 0 and <= 128_000_000 &&
                options.MaxConcurrentProcessing is > 0 and <= 8 &&
                options.ProcessingTimeout > TimeSpan.Zero && options.ProcessingTimeout <= TimeSpan.FromMinutes(2) &&
                options.UploadTimeout > TimeSpan.Zero && options.UploadTimeout <= TimeSpan.FromMinutes(10),
                "Vehicle image limits must be within the supported ranges.")
            .Validate(options => string.IsNullOrWhiteSpace(options.WikimediaContact) ||
                options.WikimediaContact.Length <= 250 && options.WikimediaContact.All(character => character is >= ' ' and <= '~' and not '(' and not ')'),
                "VehicleImages__WikimediaContact must be a printable User-Agent contact without parentheses.")
            .ValidateOnStart();
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<VehicleImageOptions>>().Value);
        services.AddSingleton<VehicleImageAdmission>();
        services.AddSingleton<IVehicleImageProcessor, VipsVehicleImageProcessor>();
        services.AddScoped<VehicleImageService>();
        services.AddScoped<WikimediaSelectionService>();
        services.AddHttpClient<WikimediaImageProvider>((provider, http) =>
        {
            var options = provider.GetRequiredService<VehicleImageOptions>();
            http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("CarTrack", typeof(ImageRegistration).Assembly.GetName().Version?.ToString(3) ?? "0.1.0"));
            if (!string.IsNullOrWhiteSpace(options.WikimediaContact))
                http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue($"({options.WikimediaContact})"));
        })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                AutomaticDecompression = DecompressionMethods.None,
            })
            .RemoveAllLoggers();
        return services;
    }
}
