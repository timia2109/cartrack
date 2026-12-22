using CarTrack.Api.Authentication;
using CarTrack.Api.History;
using CarTrack.Application.History;
using CarTrack.Application.Sharing;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class SharedVehicleOwnerEndpoints
{
    public static void MapSharedVehicleOwnerEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/vehicles/{vehicleId:guid}").RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        group.MapGet("/owners", ReadAsync).Produces<SharedVehicleOwners>().Produces(404);
        group.MapPost("/ownership/end", EndAsync).Produces(204).ProducesProblem(400).ProducesProblem(409).Produces(404);
    }

    private static async Task<IResult> ReadAsync(Guid vehicleId, HttpContext context, ISharedVehicleOwners owners, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId) return Results.Unauthorized();
        context.Response.Headers.CacheControl = "no-store";
        var result = await owners.ReadAsync(userId, vehicleId, cancellationToken);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }

    private static async Task<IResult> EndAsync(Guid vehicleId, EndOwnershipInput input, HttpContext context, ISharedVehicleOwners owners,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId) return Results.Unauthorized();
        try
        {
            var ended = await owners.EndAsync(userId, vehicleId, input.Date.ToHistoricalDate(), cancellationToken, input.ConfirmHistoricalProfile, input.ImageIds);
            return ended ? Results.NoContent() : Results.NotFound();
        }
        catch (SharingConflictException conflict) { return Problem(409, conflict.Code); }
        catch (HistoryValidationException invalid) { return Problem(400, invalid.Code); }
        catch (OwnershipConflictException conflict) { return Problem(409, conflict.Code); }
        catch (ArgumentException) { return Problem(400, "invalid_ownership_period"); }
    }

    private sealed record EndOwnershipInput(HistoricalDateInput Date, bool? ConfirmHistoricalProfile = null, IReadOnlyList<Guid>? ImageIds = null);
}
