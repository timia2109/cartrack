using CarTrack.Api.Documentation;
using CarTrack.Api.Authentication;
using CarTrack.Api.Images;
using CarTrack.Application.Images;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class WikimediaImageEndpoints
{
    public static void MapWikimediaImageEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/vehicles/{id:guid}/images/wikimedia").RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        group.MapPost("/search", SearchAsync).Produces<IReadOnlyList<WikimediaCandidate>>().Produces(404);
        group.MapPost("/import", ImportAsync).WithVersionContract().Produces<VehicleImageInfo>(201).ProducesProblem(409).Produces(404);
    }

    private static async Task<IResult> SearchAsync(Guid id, HttpContext context, WikimediaSelectionService service, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId) return Results.Unauthorized();
        context.Response.Headers.CacheControl = "no-store";
        try
        {
            var results = await service.SearchAsync(userId, id, cancellationToken);
            return results is null ? Results.NotFound() : Results.Ok(results);
        }
        catch (VehicleImageException exception) { return VehicleImageEndpoints.ImageProblem(exception); }
    }

    private static async Task<IResult> ImportAsync(Guid id, SelectionInput input, HttpContext context, WikimediaSelectionService service, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId) return Results.Unauthorized();
        try
        {
            var result = await service.ImportAsync(userId, id, input.Token, cancellationToken);
            if (result is null) return Results.NotFound();
            SetVersionHeaders(context, result.Version);
            return Results.Created($"/api/v1/vehicles/{id}/images/{result.Id}/content", result);
        }
        catch (VehicleImageException exception) { return VehicleImageEndpoints.ImageProblem(exception); }
    }

    private sealed record SelectionInput(string Token);
}
