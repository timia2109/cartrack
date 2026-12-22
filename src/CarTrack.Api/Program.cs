using System.Text.Json;
using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Api.Catalog;
using CarTrack.Api.Endpoints;
using CarTrack.Api.Documentation;
using CarTrack.Api.Profiles;
using CarTrack.Application.Vehicles;
using CarTrack.Api.Errors;
using CarTrack.Api.Health;
using CarTrack.Api.History;
using CarTrack.Api.Images;
using CarTrack.Domain.Images;
using CarTrack.Api.RecycleBin;
using CarTrack.Api.Telemetry;
using CarTrack.Application.Authentication;
using CarTrack.Infrastructure.Persistence;
using CarTrack.Domain.Vehicles;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

if (args is ["--health-check"])
{
    Environment.ExitCode = await ContainerHealthProbe.CheckAsync();
    return;
}

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.None);
builder.Logging.AddFilter("Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware", LogLevel.None);
builder.Logging.AddFilter("Microsoft.AspNetCore.Authentication", LogLevel.None);
builder.Logging.AddFilter("Microsoft.IdentityModel", LogLevel.None);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.None);
builder.Logging.AddFilter("Npgsql", LogLevel.None);
builder.Services.AddProblemDetails();
builder.Services.AddCarTrackDocumentation();
builder.Services.AddSingleton<CarTrackTelemetry>();
builder.Services.AddSingleton<CarTrackRequestMetrics>();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<VehicleImageSource>(allowIntegerValues: false));
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<PowertrainType>(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<EnergySource>(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<TransmissionType>(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<VehicleDriveType>(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
});
builder.Services.AddExceptionHandler<SanitizedExceptionHandler>();
builder.Services.AddCarTrackPersistence();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDataProtection()
    .SetApplicationName("CarTrack")
    .PersistKeysToDbContext<CarTrackDbContext>();
builder.Services.AddOptions<CarTrackSessionOptions>()
    .Bind(builder.Configuration.GetSection("Authentication"))
    .Validate(options => options.IdleTimeout > TimeSpan.Zero && options.AbsoluteTimeout > TimeSpan.Zero &&
        options.RevalidationInterval > TimeSpan.Zero, "Authentication session timeouts must be positive.")
    .Validate(options => !string.IsNullOrWhiteSpace(options.UserRole) && !string.IsNullOrWhiteSpace(options.AdminRole) &&
        options.UserRole != options.AdminRole, "Authentication roles must be distinct and nonempty.")
    .ValidateOnStart();
builder.Services.AddOptions<DatabaseOptions>()
    .Bind(builder.Configuration.GetSection("Database"))
    .Validate(options => options.MigrationLockTimeout > TimeSpan.Zero,
        "Database__MigrationLockTimeout must be positive.")
    .ValidateOnStart();
builder.Services.AddCarTrackAuthentication(builder.Configuration);
builder.Services.AddCarTrackCatalog(builder.Configuration);
builder.Services.AddCarTrackHistory(builder.Configuration);
builder.Services.AddCarTrackImages(builder.Configuration);
builder.Services.AddScoped<VehicleProfileImport>();
builder.Services.AddScoped<ProfileCatalogIdentity>();
builder.Services.AddScoped<VehicleProfileArchive>();
builder.Services.AddCarTrackRecycleBin(builder.Configuration);
builder.Services.AddHostedService<DatabaseMigrationService>();
builder.Services.AddHostedService<CatalogSyncBackgroundService>();
builder.Services.AddHostedService<SessionCleanupService>();
builder.Services.AddHealthChecks().AddCheck<DatabaseReadinessCheck>("database", tags: ["ready"]);

var app = builder.Build();

app.UseCarTrackForwardedHeaders();
if (app.Services.GetRequiredService<CarTrackTelemetry>().Provider is not null) app.UseMiddleware<CarTrackRequestMetricsMiddleware>();
app.UseExceptionHandler();
app.UseRouting();
app.UseCarTrackDocumentationSecurity();
var staticContentTypes = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
staticContentTypes.Mappings[".webmanifest"] = "application/manifest+json";
app.UseStaticFiles(new StaticFileOptions { ContentTypeProvider = staticContentTypes });
app.Use(async (context, next) =>
{
    if (context.GetEndpoint() is null)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    await next(context);
});
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<ExpectedAccountMiddleware>();
app.UseAntiforgery();
app.UseMiddleware<ApiAntiforgeryMiddleware>();
app.MapCarTrackDocumentation();
app.MapAuthenticationEndpoints();
app.MapApiKeyEndpoints();
app.MapAdminEndpoints();
app.MapCatalogEndpoints();
app.MapVehicleEndpoints();
app.MapVehicleProfileExchangeEndpoints();
app.MapVehicleImageEndpoints();
app.MapWikimediaImageEndpoints();
app.MapVehicleTechnicalDetailsEndpoints();
app.MapVehicleLookupEndpoints();
app.MapVehicleCaptureEndpoints();
app.MapHistoryOverviewEndpoints();
app.MapGlobalSearchEndpoints();
app.MapRecycleBinEndpoints();
app.MapRecycleRestorationEndpoints();
app.MapRecyclePurgeEndpoints();
app.MapStatisticsEndpoints();
app.MapCountryPreferenceEndpoints();
app.MapDrivingEventEndpoints();
app.MapOwnershipEndpoints();
app.MapSharedVehicleOwnerEndpoints();
app.MapVehicleOdometerEndpoints();
app.MapSharingEndpoints();
app.MapPlateEndpoints();
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
}).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready"),
}).AllowAnonymous();

app.MapFallback("/api/{**path}", () => Results.NotFound()).AllowAnonymous();
app.MapFallback("/auth/{**path}", () => Results.NotFound()).AllowAnonymous();
app.MapFallback("/health/{**path}", () => Results.NotFound()).AllowAnonymous();
app.MapFallback("/signin-oidc", () => Results.NotFound()).AllowAnonymous();
app.MapFallback("/signout-oidc", () => Results.NotFound()).AllowAnonymous();
app.MapFallback("/signout-callback-oidc", () => Results.NotFound()).AllowAnonymous();
app.MapFallbackToFile("index.html").AllowAnonymous();

app.Run();

public partial class Program;
