using CarTrack.Application.History;
using CarTrack.Application.Plates;
using CarTrack.Application.Vehicles;
using Microsoft.Extensions.Options;

namespace CarTrack.Api.History;

internal sealed class HistoryOptions
{
    public string TimeZone { get; set; } = "Europe/Berlin";
}

internal static class HistoryRegistration
{
    public static IServiceCollection AddCarTrackHistory(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<HistoryOptions>()
            .Bind(configuration.GetSection("App"))
            .Validate(options => !string.IsNullOrWhiteSpace(options.TimeZone) && TimeZoneInfo.TryFindSystemTimeZoneById(options.TimeZone, out _),
                "App__TimeZone must identify an available time zone.")
            .ValidateOnStart();
        services.AddSingleton(provider => new HistoryCalendar(provider.GetRequiredService<TimeProvider>(),
            TimeZoneInfo.FindSystemTimeZoneById(provider.GetRequiredService<IOptions<HistoryOptions>>().Value.TimeZone)));
        services.AddScoped<VehicleService>();
        services.AddScoped<VehicleLookupService>();
        services.AddScoped<VehicleCaptureService>();
        services.AddScoped<VehicleTechnicalDetailsService>();
        services.AddScoped<DrivingEventService>();
        services.AddScoped<OwnershipService>();
        services.AddScoped<VehicleOdometerService>();
        services.AddScoped<PlateService>();
        return services;
    }
}
