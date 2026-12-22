using CarTrack.Api.Documentation;
using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Api.History;
using CarTrack.Application.History;
using CarTrack.Application.RecycleBin;
using CarTrack.Domain.History;
using CarTrack.Domain.Images;
using CarTrack.Domain.Plates;
using CarTrack.Domain.Vehicles;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class RecycleRestorationEndpoints
{
    public static void MapRecycleRestorationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/recycle-bin/{vehicleId:guid}/{kind}/{id:guid}").RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        group.MapGet("", DetailsAsync).WithVersionContract().Produces<RestorationDetailsResponse>().Produces(404);
        group.MapPost("/restore", RestoreAsync).WithVersionContract(requiresMatch: true, returnsTag: false).Produces<RestorationResponse>().Produces(404);
    }

    private static async Task<IResult> DetailsAsync(Guid vehicleId, string kind, Guid id, HttpContext context, IRecycleBinStore store,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        if (!TryKind(kind, out var entityKind))
            return Problem(400, "invalid_recycle_target");
        var graph = await store.ReadGraphAsync(userId, vehicleId, false, cancellationToken);
        var target = graph?.Find(entityKind, id);
        if (graph is null || target?.Entry.DeletedAt is null)
            return Results.NotFound();
        var selected = graph.Tree(target).Where(node => node.Entry.DeletionOperationId == target.Entry.DeletionOperationId).ToArray();
        var plates = (await store.ReadPlatesAsync(userId, selected.Where(node => node.PlateId.HasValue).Select(node => node.PlateId!.Value).Distinct().ToArray(), cancellationToken))
            .ToDictionary(plate => plate.Id);
        var blocked = graph.DeletedParent(target);
        SetVersionHeaders(context, target.Entry.Version);
        return Results.Ok(new RestorationDetailsResponse(vehicleId, id, kind, target.Entry.Version, blocked?.Kind.ToString(), blocked?.Entry.Id,
            graph.Vehicle.ManufacturerName, graph.Vehicle.ModelName, graph.Vehicle.Nickname, selected.Select(node => Record(node, plates))));
    }

    private static RestorationRecord Record(RecycleNode node, IReadOnlyDictionary<Guid, LicensePlate> plates)
    {
        object profile = node.Entry switch
        {
            Vehicle vehicle => new { vehicle.Vin },
            DrivingEvent drive => new
            {
                Date = HistoricalDateInput.From(drive.Date), EndDate = HistoricalDateInput.From(drive.EndDate), drive.StartOdometerKm, drive.EndOdometerKm,
                drive.ManualDistanceKm, UsageType = drive.UsageType?.ToString(), drive.OtherUsageDescription, drive.Notes,
            },
            OwnershipPeriod period => new
            {
                From = HistoricalDateInput.From(period.From), Until = HistoricalDateInput.From(period.Until), Status = period.Status.ToString(),
                Type = period.Type?.ToString(), period.OtherDescription, period.TransitionFromPeriodId, period.TransitionOn,
            },
            OdometerReading reading => new { reading.Kilometers, Kind = reading.Kind.ToString(), Date = HistoricalDateInput.From(reading.Date) },
            PlateAssignment assignment => new
            {
                Plate = PlateEndpoints.Plate(plates[assignment.LicensePlateId]), ValidFrom = HistoricalDateInput.From(assignment.ValidFrom),
                ValidUntil = HistoricalDateInput.From(assignment.ValidUntil), assignment.IsPrimary, assignment.TransitionFromAssignmentId, assignment.TransitionOn,
            },
            VehicleImage image => new { Source = image.Source.ToString(), image.CreatedAt, image.Width, image.Height },
            PlateObservation observation => new { Plate = PlateEndpoints.Plate(plates[observation.LicensePlateId]) },
            _ => throw new InvalidOperationException("Unknown recycle bin record."),
        };
        return new(node.Entry.Id, node.Kind.ToString(), node.ParentId, profile);
    }

    private sealed record RestorationDetailsResponse(Guid VehicleId, Guid Id, string Kind, Guid Version, string? BlockedByKind, Guid? BlockedById,
        string ManufacturerName, string ModelName, string? Nickname, IEnumerable<RestorationRecord> Records);
    private sealed record RestorationRecord(Guid Id, string Kind, Guid? ParentId, object Profile);
    private sealed record RestorationResponse(bool Restored, IReadOnlyList<string> Warnings);

    private static async Task<IResult> RestoreAsync(Guid vehicleId, string kind, Guid id, RestoreInput input, HttpContext context,
        RecycleRestorationService restoration, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        if (!TryKind(kind, out var entityKind))
            return Problem(400, "invalid_recycle_target");
        if (ReadVersion(context, "recycle_version_required", "invalid_recycle_version", out var version) is { } invalid)
            return invalid;
        try
        {
            var request = new RestoreRequest
            {
                Vin = input.Vin is { } vin ? new RestoreVinCorrection(vin.Vin, vin.ConfirmHistoricalVin) : null,
                Driving = Project(input.Driving, (id, value) => new RestoreDrivingCorrection(id, value.ToProfile(), value.ConfirmManualReplacement, value.ConfirmOverlap)),
                Ownership = Project(input.Ownership, (id, value) => new RestoreOwnershipCorrection(id, value.ToProfile(), value.ConfirmTransitionFromPeriodId, value.ConfirmTransitionToPeriodId)),
                Readings = Project(input.Readings, (id, value) => new RestoreReadingCorrection(id, value.ToProfile())),
                Assignments = Project(input.Assignments, (id, value) => new RestoreAssignmentCorrection(id,
                    (value.Plate ?? throw new HistoryValidationException("invalid_plate_selection")).ToSelection(), value.ToProfile(), value.ConfirmTransitionFromAssignmentId, value.ConfirmTransitionToAssignmentId)),
                Observations = Project(input.Observations, (id, value) => new RestoreObservationCorrection(id, value.ToSelection())),
            };
            var result = await restoration.RestoreAsync(userId, vehicleId, entityKind, id, version, request, cancellationToken);
            if (result is null)
                return Results.NotFound();
            context.Response.Headers.CacheControl = "no-store";
            return result.Restored ? Results.Ok(new RestorationResponse(result.Restored, result.Warnings)) : Results.Problem(statusCode: 409,
                extensions: new Dictionary<string, object?> { ["code"] = "restore_conflict", ["conflicts"] = result.Conflicts.Select(conflict => new
                {
                    Kind = conflict.Kind.ToString(), conflict.Id, conflict.Code, conflict.ConflictingId, ConflictingKind = conflict.ConflictingKind?.ToString(),
                }), ["warnings"] = result.Warnings });
        }
        catch (RecycleVersionConflictException)
        {
            return Problem(409, "recycle_version_conflict");
        }
        catch (HistoricalVinConfirmationRequiredException)
        {
            return Problem(400, "historical_vin_confirmation_required");
        }
        catch (ManualDistanceReplacementRequiredException)
        {
            return Problem(409, "manual_distance_replacement_required");
        }
        catch (HistoryValidationException invalidInput)
        {
            return Problem(400, invalidInput.Code);
        }
        catch (ArgumentException)
        {
            return Problem(400, "invalid_restore_correction");
        }
    }

    private static bool TryKind(string text, out RecycleKind kind)
    {
        kind = default;
        return Enum.GetNames<RecycleKind>().Contains(text, StringComparer.Ordinal) && Enum.TryParse(text, out kind);
    }

    private static TResult[] Project<T, TResult>(IReadOnlyList<Correction<T>> corrections, Func<Guid, T, TResult> select) where T : class =>
        corrections.Select(correction => correction?.Value is { } value ? select(correction.Id, value) : throw new HistoryValidationException("invalid_restore_correction")).ToArray();

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record Correction<T> where T : class
    {
        public required Guid Id { get; init; }
        public required T Value { get; init; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record VinInput
    {
        public required string? Vin { get; init; }
        public bool ConfirmHistoricalVin { get; init; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record RestoreInput
    {
        public VinInput? Vin { get; init; }
        public IReadOnlyList<Correction<DrivingEventEndpoints.DrivingEventInput>> Driving { get; init; } = [];
        public IReadOnlyList<Correction<OwnershipEndpoints.OwnershipInput>> Ownership { get; init; } = [];
        public IReadOnlyList<Correction<OwnershipEndpoints.OdometerInput>> Readings { get; init; } = [];
        public IReadOnlyList<Correction<PlateEndpoints.AssignmentInput>> Assignments { get; init; } = [];
        public IReadOnlyList<Correction<PlateEndpoints.PlateInput>> Observations { get; init; } = [];
    }
}
