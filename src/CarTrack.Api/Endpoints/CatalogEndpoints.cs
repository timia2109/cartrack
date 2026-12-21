using System.Text.Json;
using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Api.Catalog;
using CarTrack.Application.Authentication;
using CarTrack.Application.Catalog;
using CarTrack.Application.Users;
using CarTrack.VehicleCatalog;

namespace CarTrack.Api.Endpoints;

internal static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/catalog/status", GetStatusAsync).Produces<CatalogStatus>()
            .RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);

        endpoints.MapGet("/api/v1/catalog/models/{id:guid}", GetModelAsync).Produces<CatalogModelDetails>().Produces(404)
            .RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        endpoints.MapGet("/api/v1/catalog/search", SearchAsync).Produces<CatalogSearchResponse>().ProducesProblem(400)
            .RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        var preferences = endpoints.MapGroup("/api/v1/me/preferences/vehicle-types")
            .RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        preferences.MapGet("", GetVehicleTypesAsync).Produces<IReadOnlyList<CatalogVehicleTypePreference>>();
        preferences.MapPut("/{id:guid}", SetVehicleTypeAsync).Produces(204).Produces(404);

        var admin = endpoints.MapGroup("/api/v1/admin/catalog")
            .RequireAuthorization(CarTrackAuthenticationNames.AdminPolicy);
        admin.MapPost("/sync", StartSyncAsync).Produces(202).ProducesProblem(409);
        admin.MapGet("/runs", GetRunsAsync).Produces<CatalogRunResponsePage>().ProducesProblem(400);
    }

    private static async Task<IResult> GetModelAsync(Guid id, HttpContext context, ICatalogModelReader reader,
        CancellationToken cancellationToken)
    {
        var model = await reader.ReadAsync(id, cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        return model is null ? Results.NotFound() : Results.Ok(model);
    }

    private static async Task<IResult> SearchAsync(HttpContext context, ICatalogSearch search, IUserCatalogTypePreferences preferences,
        CatalogSyncOptions options, string? q, Guid? make, Guid? model, int? year, int? page, int? limit,
        CancellationToken cancellationToken)
    {
        if (AuthenticatedAccount.GetUser(context) is not { } user)
            return Results.Unauthorized();
        var pageNumber = page ?? 1;
        var pageSize = limit ?? 25;
        if (!IsValidPagination(pageNumber, pageSize))
            return Problem(400, "invalid_pagination");
        if (q is { Length: > 240 } || q?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length > 12 || year is < 1 or > 9999)
            return Problem(400, "invalid_catalog_search");

        var types = await preferences.ReadAsync(user.Id, options.ProviderKey, cancellationToken);
        var result = await search.SearchAsync(options.ProviderKey, types.Where(type => type.Enabled).Select(type => type.Id).ToArray(),
            new CatalogSearchQuery(q, make, model, year, pageNumber, pageSize), cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new CatalogSearchResponse(pageNumber, pageSize, result.Total, result.Models));
    }

    private static async Task<IResult> GetVehicleTypesAsync(HttpContext context, IUserCatalogTypePreferences preferences,
        CatalogSyncOptions options, CancellationToken cancellationToken)
    {
        if (AuthenticatedAccount.GetUser(context) is not { } user)
            return Results.Unauthorized();
        var types = await preferences.ReadAsync(user.Id, options.ProviderKey, cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(types);
    }

    private static async Task<IResult> SetVehicleTypeAsync(Guid id, ChangeVehicleTypePreference request, HttpContext context,
        IUserCatalogTypePreferences preferences, CatalogSyncOptions options, CancellationToken cancellationToken)
    {
        if (AuthenticatedAccount.GetUser(context) is not { } user)
            return Results.Unauthorized();
        context.Response.Headers.CacheControl = "no-store";
        return await preferences.SetAsync(user.Id, options.ProviderKey, id, request.Enabled, cancellationToken)
            ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> GetStatusAsync(HttpContext context, ICatalogSyncStateStore store,
        CatalogSyncOptions options, CancellationToken cancellationToken)
    {
        var state = await store.ReadAsync(options.ProviderKey, cancellationToken);
        var applied = state?.LastApplied;
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new CatalogStatus(applied is not null, options.Repository, applied?.Tag, state?.LastAppliedAt,
            state?.LastSuccessfulCheckAt, state?.LastCheckedAt, state?.AppliedMissingEvidenceSources ?? 0,
            applied is null ? null : $"https://github.com/{options.Repository}/blob/{Uri.EscapeDataString(applied.Tag)}/DATA-LICENSE.md"));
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
        if (!IsValidPagination(pageNumber, pageSize))
            return Problem(400, "invalid_pagination");

        var history = await store.GetRunsAsync(options.ProviderKey, (pageNumber - 1) * pageSize, pageSize, cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new CatalogRunResponsePage(pageNumber, pageSize, history.Total, history.Runs.Select(run => new CatalogRunResponse(
            run.Id, run.Trigger.ToString(), run.Status.ToString(), run.StartedAt, run.CompletedAt, run.ReleaseTag,
            run.Inserted, run.Updated, run.Retired, run.Reactivated, run.Unchanged, run.MissingEvidenceSources, run.FailureCategory?.ToString(),
            run.FailureDetails is null ? null : JsonSerializer.Deserialize<JsonElement>(run.FailureDetails)))));
    }

    private sealed record CatalogStatus(bool Available, string Repository, string? Version, DateTimeOffset? LastAppliedAt,
        DateTimeOffset? LastSuccessfulCheckAt, DateTimeOffset? LastCheckedAt, long MissingEvidenceSources, string? LicenseUrl);
    internal sealed record CatalogSearchResponse(int Page, int Limit, long Total, IReadOnlyList<CatalogModelSummary> Models);
    private sealed record CatalogRunResponse(Guid Id, string Trigger, string Status, DateTimeOffset StartedAt, DateTimeOffset? CompletedAt,
        string? ReleaseTag, long Inserted, long Updated, long Retired, long Reactivated, long Unchanged, long MissingEvidenceSources,
        string? FailureCategory, JsonElement? FailureDetails);
    private sealed record CatalogRunResponsePage(int Page, int Limit, long Total, IEnumerable<CatalogRunResponse> Runs);

    private static bool IsValidPagination(int page, int limit) => page >= 1 && limit is >= 1 and <= 100 &&
        (long)(page - 1) * limit <= int.MaxValue;

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record ChangeVehicleTypePreference
    {
        public required bool Enabled { get; init; }
    }

    private static IResult Problem(int status, string code) => Results.Problem(statusCode: status,
        extensions: new Dictionary<string, object?> { ["code"] = code });
}
