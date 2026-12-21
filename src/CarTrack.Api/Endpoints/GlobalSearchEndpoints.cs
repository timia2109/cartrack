using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Api.Catalog;
using CarTrack.Application.Catalog;
using CarTrack.Application.History;
using CarTrack.Application.Images;
using CarTrack.Application.Users;
using CarTrack.Application.Vehicles;
using CarTrack.VehicleCatalog;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class GlobalSearchEndpoints
{
    public static void MapGlobalSearchEndpoints(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/v1/search", SearchAsync).RequireAuthorization(CarTrackAuthenticationNames.UserPolicy).Produces<SearchResponse>().ProducesProblem(400);

    private static async Task<IResult> SearchAsync(SearchInput input, HttpContext context, IPrivateVehicleSearch privateSearch,
        ICatalogSearch catalog, IUserCatalogTypePreferences preferences, IMainVehicleImages images, CatalogSyncOptions options, HistoryCalendar calendar,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var privatePage = input.PrivatePage ?? 1;
        var catalogPage = input.CatalogPage ?? 1;
        var limit = input.Limit ?? 15;
        if (!IsValidPagination(privatePage, limit) || !IsValidPagination(catalogPage, limit))
            return Problem(400, "invalid_pagination");
        if (string.IsNullOrWhiteSpace(input.Text) || input.Text.Length > 240 ||
            input.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length > 12)
            return Problem(400, "invalid_global_search");

        var personal = await privateSearch.SearchAsync(userId, input.Text, calendar.Today, privatePage, limit, cancellationToken);
        var allowed = await preferences.ReadAsync(userId, options.ProviderKey, cancellationToken);
        var models = await catalog.SearchAsync(options.ProviderKey, allowed.Where(type => type.Enabled).Select(type => type.Id).ToArray(),
            new CatalogSearchQuery(input.Text, null, null, null, catalogPage, limit), cancellationToken);
        var mainImages = await images.ReadAsync(userId, personal.Vehicles.Select(vehicle => vehicle.Id).ToArray(), cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new SearchResponse(new PrivateSearchResponse(privatePage, limit, personal.Total, personal.Vehicles.Select(vehicle =>
            new SearchVehicle(vehicle.Id, vehicle.ManufacturerName, vehicle.ModelName, vehicle.Nickname, vehicle.VehicleType, vehicle.BuildYear,
                vehicle.ModelYear, vehicle.Plate, mainImages.TryGetValue(vehicle.Id, out var imageId) ? imageId : null))),
            new CatalogEndpoints.CatalogSearchResponse(catalogPage, limit, models.Total, models.Models)));
    }

    private sealed record SearchVehicle(Guid Id, string ManufacturerName, string ModelName, string? Nickname, string? VehicleType,
        int? BuildYear, int? ModelYear, CurrentPlateSummary? Plate, Guid? MainImageId);
    private sealed record PrivateSearchResponse(int Page, int Limit, long Total, IEnumerable<SearchVehicle> Vehicles);
    private sealed record SearchResponse(PrivateSearchResponse Private, CatalogEndpoints.CatalogSearchResponse Catalog);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record SearchInput
    {
        public required string Text { get; init; }
        public int? PrivatePage { get; init; }
        public int? CatalogPage { get; init; }
        public int? Limit { get; init; }
    }
}
