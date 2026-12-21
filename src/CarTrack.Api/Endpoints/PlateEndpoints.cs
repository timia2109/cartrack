using CarTrack.Api.Documentation;
using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Api.History;
using CarTrack.Application.History;
using CarTrack.Application.Plates;
using CarTrack.Domain.Plates;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class PlateEndpoints
{
    public static void MapPlateEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var assignments = endpoints.MapGroup("/api/v1/vehicles/{vehicleId:guid}/plate-assignments")
            .RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        assignments.MapGet("", GetAssignmentsAsync).Produces<IEnumerable<PlateAssignmentResponse>>().Produces(404);
        assignments.MapGet("/{id:guid}", GetAssignmentAsync).WithVersionContract().Produces<PlateAssignmentResponse>().Produces(404);
        assignments.MapPost("", CreateAssignmentAsync).WithVersionContract().Produces<PlateAssignmentResponse>(201).ProducesProblem(409).Produces(404);
        assignments.MapPut("/{id:guid}", UpdateAssignmentAsync).WithVersionContract(requiresMatch: true).Produces<PlateAssignmentResponse>().Produces(404);

        var observations = endpoints.MapGroup("/api/v1/vehicles/{vehicleId:guid}/driving-events/{eventId:guid}/plate-observations")
            .RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        observations.MapGet("", GetObservationsAsync).Produces<IEnumerable<PlateObservationResponse>>().Produces(404);
        observations.MapGet("/{id:guid}", GetObservationAsync).WithVersionContract().Produces<PlateObservationResponse>().Produces(404);
        observations.MapPost("", CreateObservationAsync).WithVersionContract().Produces<PlateObservationResponse>(201).ProducesProblem(409).Produces(404);
        observations.MapPut("/{id:guid}", UpdateObservationAsync).WithVersionContract(requiresMatch: true).Produces<PlateObservationResponse>().Produces(404);
    }

    private static async Task<IResult> GetAssignmentsAsync(Guid vehicleId, HttpContext context, PlateService plates, HistoryCalendar calendar,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var result = await plates.ReadAssignmentsAsync(userId, vehicleId, cancellationToken);
        if (result is null)
            return Results.NotFound();
        var today = calendar.Today;
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(result.Select(assignment => Assignment(assignment, today, [])));
    }

    private static async Task<IResult> GetAssignmentAsync(Guid vehicleId, Guid id, HttpContext context, PlateService plates, HistoryCalendar calendar,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var result = await plates.ReadAssignmentsAsync(userId, vehicleId, cancellationToken);
        var assignment = result?.SingleOrDefault(row => row.Assignment.Id == id);
        if (assignment is null)
            return Results.NotFound();
        SetVersionHeaders(context, assignment.Assignment.Version);
        return Results.Ok(Assignment(assignment, calendar.Today, []));
    }

    private static Task<IResult> CreateAssignmentAsync(Guid vehicleId, AssignmentInput input, HttpContext context, PlateService plates,
        HistoryCalendar calendar, CancellationToken cancellationToken) => WriteAssignmentAsync(vehicleId, null, null, input, context, plates, calendar, cancellationToken);

    private static Task<IResult> UpdateAssignmentAsync(Guid vehicleId, Guid id, AssignmentInput input, HttpContext context, PlateService plates,
        HistoryCalendar calendar, CancellationToken cancellationToken)
    {
        if (ReadVersion(context, "plate_assignment_version_required", "invalid_plate_assignment_version", out var version) is { } invalid)
            return Task.FromResult(invalid);
        return WriteAssignmentAsync(vehicleId, id, version, input, context, plates, calendar, cancellationToken);
    }

    private static async Task<IResult> WriteAssignmentAsync(Guid vehicleId, Guid? id, Guid? version, AssignmentInput input,
        HttpContext context, PlateService plates, HistoryCalendar calendar, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        try
        {
            var result = await plates.WriteAssignmentAsync(userId, vehicleId, id, version, (input.Plate ?? throw new HistoryValidationException("invalid_plate_selection")).ToSelection(), input.ToProfile(),
                input.ConfirmTransitionFromAssignmentId, input.ConfirmTransitionToAssignmentId, cancellationToken);
            if (result is null)
                return Results.NotFound();
            SetVersionHeaders(context, result.Detail.Assignment.Version);
            var response = Assignment(result.Detail, calendar.Today, result.Warnings);
            return id is null ? Results.Created($"/api/v1/vehicles/{vehicleId}/plate-assignments/{result.Detail.Assignment.Id}", response) : Results.Ok(response);
        }
        catch (PlateAssignmentConflictException conflict)
        {
            return Results.Problem(statusCode: 409, extensions: new Dictionary<string, object?>
            {
                ["code"] = conflict.Code, ["conflictingAssignmentId"] = conflict.ConflictingAssignmentId,
            });
        }
        catch (HistoryVersionConflictException)
        {
            return Problem(409, "plate_assignment_version_conflict");
        }
        catch (HistoryValidationException invalid)
        {
            return Problem(400, invalid.Code);
        }
        catch (ArgumentException)
        {
            return Problem(400, "invalid_plate_assignment");
        }
    }

    private static async Task<IResult> GetObservationsAsync(Guid vehicleId, Guid eventId, HttpContext context, PlateService plates,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var result = await plates.ReadObservationsAsync(userId, vehicleId, eventId, cancellationToken);
        if (result is null)
            return Results.NotFound();
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(result.Select(Observation));
    }

    private static async Task<IResult> GetObservationAsync(Guid vehicleId, Guid eventId, Guid id, HttpContext context, PlateService plates,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var result = await plates.ReadObservationsAsync(userId, vehicleId, eventId, cancellationToken);
        var observation = result?.SingleOrDefault(row => row.Observation.Id == id);
        if (observation is null)
            return Results.NotFound();
        SetVersionHeaders(context, observation.Observation.Version);
        return Results.Ok(Observation(observation));
    }

    private static Task<IResult> CreateObservationAsync(Guid vehicleId, Guid eventId, PlateInput input, HttpContext context, PlateService plates,
        CancellationToken cancellationToken) => WriteObservationAsync(vehicleId, eventId, null, null, input, context, plates, cancellationToken);

    private static Task<IResult> UpdateObservationAsync(Guid vehicleId, Guid eventId, Guid id, PlateInput input, HttpContext context, PlateService plates,
        CancellationToken cancellationToken)
    {
        if (ReadVersion(context, "plate_observation_version_required", "invalid_plate_observation_version", out var version) is { } invalid)
            return Task.FromResult(invalid);
        return WriteObservationAsync(vehicleId, eventId, id, version, input, context, plates, cancellationToken);
    }

    private static async Task<IResult> WriteObservationAsync(Guid vehicleId, Guid eventId, Guid? id, Guid? version, PlateInput input,
        HttpContext context, PlateService plates, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        try
        {
            var result = await plates.WriteObservationAsync(userId, vehicleId, eventId, id, version, input.ToSelection(), cancellationToken);
            if (result is null)
                return Results.NotFound();
            SetVersionHeaders(context, result.Observation.Version);
            var response = Observation(result);
            return id is null ? Results.Created($"/api/v1/vehicles/{vehicleId}/driving-events/{eventId}/plate-observations/{result.Observation.Id}", response) : Results.Ok(response);
        }
        catch (DuplicatePlateObservationException)
        {
            return Problem(409, "duplicate_plate_observation");
        }
        catch (HistoryVersionConflictException)
        {
            return Problem(409, "plate_observation_version_conflict");
        }
        catch (HistoryValidationException invalid)
        {
            return Problem(400, invalid.Code);
        }
        catch (ArgumentException)
        {
            return Problem(400, "invalid_plate_observation");
        }
    }

    internal static PlateResponse Plate(LicensePlate plate) => new(plate.Id, plate.CountryCode, plate.DisplayValue, plate.CanonicalValue is not null);

    private static PlateAssignmentResponse Assignment(PlateAssignmentDetail detail, DateOnly today, IReadOnlyList<string> warnings) => new(
        detail.Assignment.Id, detail.Assignment.VehicleId, detail.Assignment.Version, Plate(detail.Plate),
        HistoricalDateInput.From(detail.Assignment.ValidFrom), HistoricalDateInput.From(detail.Assignment.ValidUntil),
        detail.Assignment.IsPrimary, detail.Assignment.IsActiveOn(today), detail.Assignment.TransitionFromAssignmentId, detail.Assignment.TransitionOn, warnings);

    private static PlateObservationResponse Observation(PlateObservationDetail detail) => new(detail.Observation.Id,
        detail.Observation.DrivingEventId, detail.Observation.Version, Plate(detail.Plate));

    internal sealed record PlateResponse(Guid Id, string CountryCode, string DisplayValue, bool HasCanonicalIdentity);
    private sealed record PlateAssignmentResponse(Guid Id, Guid VehicleId, Guid Version, PlateResponse Plate, HistoricalDateInput? ValidFrom,
        HistoricalDateInput? ValidUntil, bool IsPrimary, bool IsActive, Guid? TransitionFromAssignmentId, DateOnly? TransitionOn, IReadOnlyList<string> Warnings);
    private sealed record PlateObservationResponse(Guid Id, Guid DrivingEventId, Guid Version, PlateResponse Plate);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed record PlateInput
    {
        public Guid? ExistingId { get; init; }
        public string? CountryCode { get; init; }
        public string? DisplayValue { get; init; }
        public PlateSelection ToSelection() => new(ExistingId, CountryCode, DisplayValue);
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed record AssignmentInput
    {
        public required PlateInput Plate { get; init; }
        public required HistoricalDateInput ValidFrom { get; init; }
        public HistoricalDateInput? ValidUntil { get; init; }
        public bool IsPrimary { get; init; }
        public Guid? ConfirmTransitionFromAssignmentId { get; init; }
        public Guid? ConfirmTransitionToAssignmentId { get; init; }
        public PlateAssignmentProfile ToProfile() => new()
        {
            ValidFrom = (ValidFrom ?? throw new HistoryValidationException("plate_assignment_start_required")).ToHistoricalDate(),
            ValidUntil = ValidUntil?.ToHistoricalDate(), IsPrimary = IsPrimary,
        };
    }
}
