using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Api.History;
using CarTrack.Application.Authentication;
using CarTrack.Application.Vehicles;
using CarTrack.Domain.Plates;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class VehicleLookupEndpoints
{
    public static void MapVehicleLookupEndpoints(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/v1/vehicles/lookup", LookupAsync).RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);

    private static async Task<IResult> LookupAsync(LookupInput input, HttpContext context, VehicleLookupService lookup, CancellationToken cancellationToken)
    {
        if (context.Items[CarTrackCookieEvents.SessionAccessKey] is not SessionAccess { User: { } user })
            return Results.Unauthorized();
        try
        {
            var plate = string.IsNullOrWhiteSpace(input.Plate) ? null : PlateNumber.FromInput(input.CountryCode ?? user.DefaultPlateCountryCode ?? "DE", input.Plate);
            var result = await lookup.LookupAsync(user.Id, input.Vin, plate, input.Date?.ToHistoricalDate(), cancellationToken);
            context.Response.Headers.CacheControl = "no-store";
            return Results.Ok(new
            {
                result.VinVehicle,
                Confirmed = result.Confirmed.Select(Assignment), Earlier = result.Earlier.Select(Assignment),
                Possible = result.Possible.Select(Assignment), Undated = result.Undated.Select(Assignment),
                Observations = result.Observations.Select(Observation),
            });
        }
        catch (ArgumentException)
        {
            return Problem(400, "invalid_vehicle_lookup");
        }
    }

    private static object Assignment(LookupAssignmentMatch match) => new
    {
        AssignmentId = match.Match.Assignment.Id, Vehicle = match.Match.Vehicle, Plate = PlateEndpoints.Plate(match.Match.Plate),
        ValidFrom = HistoricalDateInput.From(match.Match.Assignment.ValidFrom), ValidUntil = HistoricalDateInput.From(match.Match.Assignment.ValidUntil),
        match.ExactPlateIdentity, match.ConfirmedTransitionDay,
    };

    private static object Observation(LookupObservationMatch match) => new
    {
        ObservationId = match.Match.Observation.Id, match.Match.Observation.DrivingEventId, Vehicle = match.Match.Vehicle,
        Plate = PlateEndpoints.Plate(match.Match.Plate), Date = HistoricalDateInput.From(match.Match.Date), EndDate = HistoricalDateInput.From(match.Match.EndDate),
        match.ExactPlateIdentity,
    };

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record LookupInput
    {
        public string? Vin { get; init; }
        public string? Plate { get; init; }
        public string? CountryCode { get; init; }
        public HistoricalDateInput? Date { get; init; }
    }
}
