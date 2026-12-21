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
        endpoints.MapPost("/api/v1/vehicles/lookup", LookupAsync).RequireAuthorization(CarTrackAuthenticationNames.UserPolicy).Produces<LookupResponse>().ProducesProblem(400);

    private static async Task<IResult> LookupAsync(LookupInput input, HttpContext context, VehicleLookupService lookup, CancellationToken cancellationToken)
    {
        if (AuthenticatedAccount.GetUser(context) is not { } user)
            return Results.Unauthorized();
        try
        {
            var plate = string.IsNullOrWhiteSpace(input.Plate) ? null : PlateNumber.FromInput(input.CountryCode ?? user.DefaultPlateCountryCode ?? "DE", input.Plate);
            var result = await lookup.LookupAsync(user.Id, input.Vin, plate, input.Date?.ToHistoricalDate(), cancellationToken);
            context.Response.Headers.CacheControl = "no-store";
            return Results.Ok(new LookupResponse(result.VinVehicle, result.Confirmed.Select(Assignment), result.Earlier.Select(Assignment),
                result.Possible.Select(Assignment), result.Undated.Select(Assignment), result.Observations.Select(Observation)));
        }
        catch (ArgumentException)
        {
            return Problem(400, "invalid_vehicle_lookup");
        }
    }

    private static LookupAssignmentResponse Assignment(LookupAssignmentMatch match) => new(match.Match.Assignment.Id, match.Match.Vehicle,
        PlateEndpoints.Plate(match.Match.Plate), HistoricalDateInput.From(match.Match.Assignment.ValidFrom),
        HistoricalDateInput.From(match.Match.Assignment.ValidUntil), match.ExactPlateIdentity, match.ConfirmedTransitionDay);

    private static LookupObservationResponse Observation(LookupObservationMatch match) => new(match.Match.Observation.Id,
        match.Match.Observation.DrivingEventId, match.Match.Vehicle, PlateEndpoints.Plate(match.Match.Plate), HistoricalDateInput.From(match.Match.Date),
        HistoricalDateInput.From(match.Match.EndDate), match.ExactPlateIdentity);

    private sealed record LookupAssignmentResponse(Guid AssignmentId, VehicleLookupSummary Vehicle, PlateEndpoints.PlateResponse Plate,
        HistoricalDateInput? ValidFrom, HistoricalDateInput? ValidUntil, bool ExactPlateIdentity, bool ConfirmedTransitionDay);
    private sealed record LookupObservationResponse(Guid ObservationId, Guid DrivingEventId, VehicleLookupSummary Vehicle,
        PlateEndpoints.PlateResponse Plate, HistoricalDateInput? Date, HistoricalDateInput? EndDate, bool ExactPlateIdentity);
    private sealed record LookupResponse(VehicleLookupSummary? VinVehicle, IEnumerable<LookupAssignmentResponse> Confirmed,
        IEnumerable<LookupAssignmentResponse> Earlier, IEnumerable<LookupAssignmentResponse> Possible, IEnumerable<LookupAssignmentResponse> Undated,
        IEnumerable<LookupObservationResponse> Observations);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record LookupInput
    {
        public string? Vin { get; init; }
        public string? Plate { get; init; }
        public string? CountryCode { get; init; }
        public HistoricalDateInput? Date { get; init; }
    }
}
