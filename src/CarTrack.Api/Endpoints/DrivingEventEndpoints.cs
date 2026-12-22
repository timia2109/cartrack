using CarTrack.Api.Documentation;
using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Api.History;
using CarTrack.Application.History;
using CarTrack.Application.Sharing;
using CarTrack.Domain.History;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class DrivingEventEndpoints
{
    public static void MapDrivingEventEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var entries = endpoints.MapGroup("/api/v1/vehicles/{vehicleId:guid}/driving-events")
            .RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        entries.MapGet("", GetEntriesAsync).Produces<DrivingEventPageResponse>().ProducesProblem(400).Produces(404);
        entries.MapGet("/{id:guid}", GetEntryAsync).WithVersionContract().Produces<DrivingEventResponse>().Produces(404);
        entries.MapPost("", CreateEntryAsync).WithVersionContract().Produces<DrivingEventResponse>(201).ProducesProblem(409).Produces(404);
        entries.MapPut("/{id:guid}", UpdateEntryAsync).WithVersionContract(requiresMatch: true).Produces<DrivingEventResponse>().Produces(404);
    }

    private static async Task<IResult> GetEntriesAsync(Guid vehicleId, HttpContext context, DrivingEventService entries,
        int? page, int? limit, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var pageNumber = page ?? 1;
        var pageSize = limit ?? 25;
        if (!IsValidPagination(pageNumber, pageSize))
            return Problem(400, "invalid_pagination");
        var result = await entries.ReadActiveAsync(userId, vehicleId, (pageNumber - 1) * pageSize, pageSize, cancellationToken);
        if (result is null)
            return Results.NotFound();
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new DrivingEventPageResponse(pageNumber, pageSize, result.Total, result.Events.Select(entry =>
            Detail(DrivingEventService.Result(entry), vehicleId, result.Drivers.GetValueOrDefault(entry.UserId), entry.UserId == userId && entry.VehicleId == vehicleId))));
    }

    private static async Task<IResult> GetEntryAsync(Guid vehicleId, Guid id, HttpContext context, DrivingEventService entries,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var entry = await entries.FindActiveAsync(userId, vehicleId, id, cancellationToken);
        if (entry is null)
            return Results.NotFound();
        SetVersionHeaders(context, entry.Version);
        return Results.Ok(Detail(DrivingEventService.Result(entry)));
    }

    private static Task<IResult> CreateEntryAsync(Guid vehicleId, DrivingEventInput input, HttpContext context, DrivingEventService entries,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Task.FromResult(Results.Unauthorized());
        return WriteAsync(context, () => entries.CreateAsync(userId, vehicleId, input.ToProfile(), input.ConfirmManualReplacement,
            input.ConfirmOverlap, cancellationToken), created: true);
    }

    private static Task<IResult> UpdateEntryAsync(Guid vehicleId, Guid id, DrivingEventInput input, HttpContext context, DrivingEventService entries,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Task.FromResult(Results.Unauthorized());
        if (ReadVersion(context, "driving_event_version_required", "invalid_driving_event_version", out var version) is { } invalid)
            return Task.FromResult(invalid);
        return WriteAsync(context, () => entries.UpdateAsync(userId, vehicleId, id, version, input.ToProfile(), input.ConfirmManualReplacement,
            input.ConfirmOverlap, cancellationToken), created: false);
    }

    private static async Task<IResult> WriteAsync(HttpContext context, Func<Task<DrivingEventWriteResult?>> write, bool created)
    {
        try
        {
            var result = await write();
            if (result is null)
                return Results.NotFound();
            SetVersionHeaders(context, result.Event.Version);
            var response = Detail(result);
            return created ? Results.Created($"/api/v1/vehicles/{result.Event.VehicleId}/driving-events/{result.Event.Id}", response) : Results.Ok(response);
        }
        catch (DrivingOverlapConfirmationRequiredException overlap)
        {
            return Results.Problem(statusCode: 409, extensions: new Dictionary<string, object?>
            {
                ["code"] = "driving_overlap_confirmation_required", ["conflictingEventIds"] = overlap.ConflictingEventIds,
            });
        }
        catch (HistoryVersionConflictException)
        {
            return Problem(409, "driving_event_version_conflict");
        }
        catch (ManualDistanceReplacementRequiredException)
        {
            return Problem(409, "manual_distance_replacement_required");
        }
        catch (HistoryValidationException invalid)
        {
            return Problem(400, invalid.Code);
        }
        catch (ArgumentException)
        {
            return Problem(400, "invalid_driving_event");
        }
    }

    private static DrivingEventResponse Detail(DrivingEventWriteResult result, Guid? visibleVehicleId = null, DirectoryUser? driver = null, bool canEdit = true)
    {
        var entry = result.Event;
        return new(entry.Id, visibleVehicleId ?? entry.VehicleId, entry.Version, HistoricalDateInput.From(entry.Date), HistoricalDateInput.From(entry.EndDate),
            entry.StartOdometerKm, entry.EndOdometerKm, entry.ManualDistanceKm, entry.Distance.Kilometers, entry.UsageType?.ToString(),
            canEdit ? entry.OtherUsageDescription : null, canEdit ? entry.Notes : null, entry.CreatedAt, entry.UpdatedAt, result.Warnings, driver, canEdit);
    }

    private sealed record DrivingEventResponse(Guid Id, Guid VehicleId, Guid Version, HistoricalDateInput? Date, HistoricalDateInput? EndDate,
        decimal? StartOdometerKm, decimal? EndOdometerKm, decimal? ManualDistanceKm, decimal? DistanceKm, string? UsageType,
        string? OtherUsageDescription, string? Notes, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<string> Warnings,
        DirectoryUser? Driver, bool CanEdit);
    private sealed record DrivingEventPageResponse(int Page, int Limit, long Total, IEnumerable<DrivingEventResponse> Events);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed record DrivingEventInput
    {
        public HistoricalDateInput? Date { get; init; }
        public HistoricalDateInput? EndDate { get; init; }
        public decimal? StartOdometerKm { get; init; }
        public decimal? EndOdometerKm { get; init; }
        public decimal? ManualDistanceKm { get; init; }
        public string? UsageType { get; init; }
        public string? OtherUsageDescription { get; init; }
        public string? Notes { get; init; }
        public bool ConfirmManualReplacement { get; init; }
        public bool ConfirmOverlap { get; init; }

        public DrivingEventProfile ToProfile()
        {
            DrivingUsageType? usage = null;
            if (UsageType is not null)
            {
                if (!Enum.GetNames<DrivingUsageType>().Contains(UsageType, StringComparer.Ordinal) || !Enum.TryParse<DrivingUsageType>(UsageType, out var parsed))
                    throw new HistoryValidationException("invalid_driving_usage_type");
                usage = parsed;
            }
            return new DrivingEventProfile
            {
                Date = Date?.ToHistoricalDate(), EndDate = EndDate?.ToHistoricalDate(), StartOdometerKm = StartOdometerKm,
                EndOdometerKm = EndOdometerKm, ManualDistanceKm = ManualDistanceKm, UsageType = usage,
                OtherUsageDescription = OtherUsageDescription, Notes = Notes,
            };
        }
    }
}
