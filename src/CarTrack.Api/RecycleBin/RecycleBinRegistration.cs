using CarTrack.Application.RecycleBin;
using Microsoft.Extensions.Options;

namespace CarTrack.Api.RecycleBin;

internal sealed class RecycleBinOptions
{
    public int RetentionDays { get; set; } = 30;
}

internal static class RecycleBinRegistration
{
    public static IServiceCollection AddCarTrackRecycleBin(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RecycleBinOptions>().Bind(configuration.GetSection("RecycleBin"))
            .Validate(options => options.RetentionDays is >= 1 and <= 36500, "RecycleBin__RetentionDays must be between 1 and 36500.")
            .ValidateOnStart();
        services.AddSingleton(provider => new RecycleBinPolicy(provider.GetRequiredService<IOptions<RecycleBinOptions>>().Value.RetentionDays));
        services.AddScoped<RecycleBinService>();
        services.AddScoped<RecycleRestorationService>();
        services.AddScoped<RecyclePurgeService>();
        services.AddHostedService<RecycleCleanupService>();
        return services;
    }
}
