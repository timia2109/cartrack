using System.Reflection;
using CarTrack.Api.Authentication;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CarTrack.Api.Endpoints;

internal static class AdminEndpoints
{
    public static void MapAdminEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGroup("/api/v1/admin")
            .RequireAuthorization(CarTrackAuthenticationNames.AdminPolicy)
            .MapGet("/status", GetStatusAsync).Produces<AdminStatus>();
    }

    private static async Task<IResult> GetStatusAsync(HttpContext context, HealthCheckService healthChecks,
        CancellationToken cancellationToken)
    {
        var report = await healthChecks.CheckHealthAsync(registration => registration.Tags.Contains("ready"), cancellationToken);
        var assembly = typeof(Program).Assembly;
        var informationalVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString() ?? "unknown";
        var versionParts = informationalVersion.Split('+', 2);
        var commit = versionParts.Length == 2 && versionParts[1].Length is 40 or 64 && versionParts[1].All(Uri.IsHexDigit)
            ? versionParts[1] : null;

        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new AdminStatus(versionParts[0], commit, report.Status.ToString()));
    }
    private sealed record AdminStatus(string Version, string? Commit, string DatabaseStatus);
}
