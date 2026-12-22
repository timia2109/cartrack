using CarTrack.Api.Authentication;
using CarTrack.Application.History;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class VehicleOdometerEndpoints
{
    public static void MapVehicleOdometerEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/vehicles/{vehicleId:guid}/odometer")
            .RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        group.MapGet("", ReadAsync).Produces<VehicleOdometerOverview>().Produces(404);
        group.MapPost("", WriteAsync).Produces<VehicleOdometerOverview>().ProducesProblem(400).ProducesProblem(409).Produces(404);
    }

    private static async Task<IResult> ReadAsync(Guid vehicleId, HttpContext context, VehicleOdometerService service, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var result = await service.ReadAsync(userId, vehicleId, cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        return result is null ? Results.NotFound() : Results.Ok(result);
    }

    private static async Task<IResult> WriteAsync(Guid vehicleId, VehicleOdometerInput input, HttpContext context, VehicleOdometerService service,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        try
        {
            var result = await service.WriteAsync(userId, vehicleId, input, cancellationToken);
            context.Response.Headers.CacheControl = "no-store";
            return result is null ? Results.NotFound() : Results.Ok(result);
        }
        catch (HistoryValidationException invalid)
        {
            return Problem(invalid.Code == "odometer_request_conflict" ? 409 : 400, invalid.Code);
        }
    }
}
