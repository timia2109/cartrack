using CarTrack.Application.Images;
using CarTrack.Infrastructure.Images;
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
            .ValidateOnStart();
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<VehicleImageOptions>>().Value);
        services.AddSingleton<VehicleImageAdmission>();
        services.AddSingleton<IVehicleImageProcessor, VipsVehicleImageProcessor>();
        services.AddScoped<VehicleImageService>();
        return services;
    }
}
