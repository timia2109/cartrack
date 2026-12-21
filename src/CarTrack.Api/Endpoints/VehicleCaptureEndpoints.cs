using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Application.History;
using CarTrack.Application.Plates;
using CarTrack.Application.Vehicles;
using CarTrack.Domain.History;
using CarTrack.Domain.Plates;
using CarTrack.Domain.Vehicles;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class VehicleCaptureEndpoints
{
    public static void MapVehicleCaptureEndpoints(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/v1/vehicles/capture", CaptureAsync).RequireAuthorization(CarTrackAuthenticationNames.UserPolicy).Produces<VehicleCaptureResult>(201).ProducesProblem(400).ProducesProblem(409).Produces(404);

    private static async Task<IResult> CaptureAsync(CaptureInput input, HttpContext context, VehicleCaptureService capture,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        try
        {
            var request = new VehicleCaptureRequest(input.ExistingVehicleId, input.NewVehicle?.ToProfile(),
                input.NewVehicle?.ConfirmHistoricalVin ?? false,
                input.Driving is { } driving ? new CaptureDriving(driving.ToProfile(), driving.ConfirmManualReplacement, driving.ConfirmOverlap) : null,
                input.Ownership is { } ownership ? new CaptureOwnership(ownership.ToProfile(), ownership.ConfirmTransitionFromPeriodId, ownership.ConfirmTransitionToPeriodId) : null,
                input.Assignment is { } assignment ? new CaptureAssignment((assignment.Plate ?? throw new HistoryValidationException("invalid_plate_selection")).ToSelection(), assignment.ToProfile(),
                    assignment.ConfirmTransitionFromAssignmentId, assignment.ConfirmTransitionToAssignmentId) : null,
                input.Observation?.ToSelection());
            var result = await capture.CaptureAsync(userId, request, cancellationToken);
            if (result is null)
                return Results.NotFound();
            context.Response.Headers.CacheControl = "no-store";
            return Results.Created($"/api/v1/vehicles/{result.VehicleId}", result);
        }
        catch (DuplicateVehicleVinException duplicate)
        {
            return Conflict("duplicate_vin", "existingVehicleId", duplicate.ExistingVehicleId);
        }
        catch (DrivingOverlapConfirmationRequiredException overlap)
        {
            return Conflict("driving_overlap_confirmation_required", "conflictingEventIds", overlap.ConflictingEventIds);
        }
        catch (OwnershipConflictException conflict)
        {
            return Conflict(conflict.Code, "conflictingPeriodId", conflict.ConflictingPeriodId);
        }
        catch (PlateAssignmentConflictException conflict)
        {
            return Conflict(conflict.Code, "conflictingAssignmentId", conflict.ConflictingAssignmentId);
        }
        catch (HistoricalVinConfirmationRequiredException)
        {
            return Problem(400, "historical_vin_confirmation_required");
        }
        catch (ManualDistanceReplacementRequiredException)
        {
            return Problem(409, "manual_distance_replacement_required");
        }
        catch (VehicleValidationException invalid)
        {
            return Problem(400, invalid.Code);
        }
        catch (HistoryValidationException invalid)
        {
            return Problem(400, invalid.Code);
        }
        catch (ArgumentException)
        {
            return Problem(400, "invalid_vehicle_capture");
        }
    }

    private static IResult Conflict(string code, string key, object? value) => Results.Problem(statusCode: 409,
        extensions: new Dictionary<string, object?> { ["code"] = code, [key] = value });

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record CaptureInput
    {
        public Guid? ExistingVehicleId { get; init; }
        public VehicleEndpoints.VehicleInput? NewVehicle { get; init; }
        public DrivingEventEndpoints.DrivingEventInput? Driving { get; init; }
        public OwnershipEndpoints.OwnershipInput? Ownership { get; init; }
        public PlateEndpoints.AssignmentInput? Assignment { get; init; }
        public PlateEndpoints.PlateInput? Observation { get; init; }
    }
}
