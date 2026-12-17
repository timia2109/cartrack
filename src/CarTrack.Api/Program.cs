using CarTrack.Api.Errors;
using CarTrack.Api.Health;
using CarTrack.Application.Authentication;
using CarTrack.Infrastructure.Persistence;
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
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.None);
builder.Logging.AddFilter("Npgsql", LogLevel.None);
builder.Services.AddProblemDetails();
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
builder.Services.AddHostedService<DatabaseMigrationService>();
builder.Services.AddHealthChecks().AddCheck<DatabaseReadinessCheck>("database", tags: ["ready"]);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStaticFiles();
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
}).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready"),
}).AllowAnonymous();

app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallback("/auth/{**path}", () => Results.NotFound());
app.MapFallback("/health/{**path}", () => Results.NotFound());
app.MapFallback("/signin-oidc", () => Results.NotFound());
app.MapFallback("/signout-oidc", () => Results.NotFound());
app.MapFallback("/signout-callback-oidc", () => Results.NotFound());
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program;
