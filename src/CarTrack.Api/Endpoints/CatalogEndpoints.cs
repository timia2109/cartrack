using System.Text.Json;
using CarTrack.Api.Authentication;
using CarTrack.Api.Catalog;
using CarTrack.Application.Catalog;
using CarTrack.VehicleCatalog;

namespace CarTrack.Api.Endpoints;

internal static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/catalog/status", GetStatusAsync)
            .RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);

        endpoints.MapGet("/api/v1/catalog/models/{id:guid}", GetModelAsync)
            .RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);

        var admin = endpoints.MapGroup("/api/v1/admin/catalog")
            .RequireAuthorization(CarTrackAuthenticationNames.AdminPolicy);
        admin.MapPost("/sync", StartSyncAsync);
        admin.MapGet("/runs", GetRunsAsync);
    }

    private static async Task<IResult> GetModelAsync(Guid id, HttpContext context, ICatalogModelReader reader,
        CancellationToken cancellationToken)
    {
        var model = await reader.ReadAsync(id, cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        return model is null ? Results.NotFound() : Results.Ok(model);
    }

    private static async Task<IResult> GetStatusAsync(HttpContext context, ICatalogSyncStateStore store,
        CatalogSyncOptions options, CancellationToken cancellationToken)
    {
        var state = await store.ReadAsync(options.ProviderKey, cancellationToken);
        var applied = state?.LastApplied;
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new
        {
            Available = applied is not null,
            Repository = options.Repository,
            Version = applied?.Tag,
            LastAppliedAt = state?.LastAppliedAt,
            LastSuccessfulCheckAt = state?.LastSuccessfulCheckAt,
            LastCheckedAt = state?.LastCheckedAt,
            MissingEvidenceSources = state?.AppliedMissingEvidenceSources ?? 0,
            LicenseUrl = applied is null ? null : $"https://github.com/{options.Repository}/blob/{Uri.EscapeDataString(applied.Tag)}/DATA-LICENSE.md",
        });
    }

    private static async Task<IResult> StartSyncAsync(HttpContext context, CatalogSyncCoordinator coordinator,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var request = coordinator.TryRequest();
        if (request is null)
            return Problem(409, "catalog_sync_busy");

        return await request.WaitAsync(cancellationToken) switch
        {
            CatalogJobAdmission.Accepted => Results.Accepted("/api/v1/admin/catalog/runs"),
            CatalogJobAdmission.Busy => Problem(409, "catalog_sync_busy"),
            _ => Problem(503, "catalog_sync_unavailable"),
        };
    }

    private static async Task<IResult> GetRunsAsync(HttpContext context, ICatalogSyncStateStore store,
        CatalogSyncOptions options, int? page, int? limit, CancellationToken cancellationToken)
    {
        var pageNumber = page ?? 1;
        var pageSize = limit ?? 25;
        if (pageNumber < 1 || pageSize is < 1 or > 100 || (long)(pageNumber - 1) * pageSize > int.MaxValue)
            return Problem(400, "invalid_pagination");

        var history = await store.GetRunsAsync(options.ProviderKey, (pageNumber - 1) * pageSize, pageSize, cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new
        {
            Page = pageNumber,
            Limit = pageSize,
            history.Total,
            Runs = history.Runs.Select(run => new
            {
                run.Id,
                Trigger = run.Trigger.ToString(),
                Status = run.Status.ToString(),
                run.StartedAt,
                run.CompletedAt,
                run.ReleaseTag,
                run.Inserted,
                run.Updated,
                run.Retired,
                run.Reactivated,
                run.Unchanged,
                run.MissingEvidenceSources,
                FailureCategory = run.FailureCategory?.ToString(),
                FailureDetails = run.FailureDetails is null ? (JsonElement?)null : JsonSerializer.Deserialize<JsonElement>(run.FailureDetails),
            }),
        });
    }

    private static IResult Problem(int status, string code) => Results.Problem(statusCode: status,
        extensions: new Dictionary<string, object?> { ["code"] = code });
}
