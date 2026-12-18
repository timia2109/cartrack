using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Api.History;
using CarTrack.Application.History;
using CarTrack.Domain.History;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class OwnershipEndpoints
{
    public static void MapOwnershipEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var periods = endpoints.MapGroup("/api/v1/vehicles/{vehicleId:guid}/ownership-periods")
            .RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        periods.MapGet("", GetPeriodsAsync);
        periods.MapGet("/{id:guid}", GetPeriodAsync);
        periods.MapPost("", CreatePeriodAsync);
        periods.MapPut("/{id:guid}", UpdatePeriodAsync);
        periods.MapGet("/{periodId:guid}/odometer-readings/{id:guid}", GetReadingAsync);
        periods.MapPost("/{periodId:guid}/odometer-readings", CreateReadingAsync);
        periods.MapPut("/{periodId:guid}/odometer-readings/{id:guid}", UpdateReadingAsync);
    }

    private static async Task<IResult> GetPeriodsAsync(Guid vehicleId, HttpContext context, OwnershipService ownership,
        HistoryCalendar calendar, int? page, int? limit, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var pageNumber = page ?? 1;
        var pageSize = limit ?? 25;
        if (!IsValidPagination(pageNumber, pageSize))
            return Problem(400, "invalid_pagination");
        var result = await ownership.ReadActiveAsync(userId, vehicleId, (pageNumber - 1) * pageSize, pageSize, cancellationToken);
        if (result is null)
            return Results.NotFound();
        var today = calendar.Today;
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new { Page = pageNumber, Limit = pageSize, result.Total, Periods = result.Periods.Select(period => Detail(period, today, [])) });
    }

    private static async Task<IResult> GetPeriodAsync(Guid vehicleId, Guid id, HttpContext context, OwnershipService ownership,
        HistoryCalendar calendar, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var result = await ownership.ReadDetailAsync(userId, vehicleId, id, cancellationToken);
        if (result is null)
            return Results.NotFound();
        SetVersionHeaders(context, result.Period.Version);
        return Results.Ok(Detail(result, calendar.Today, []));
    }

    private static Task<IResult> CreatePeriodAsync(Guid vehicleId, OwnershipInput input, HttpContext context, OwnershipService ownership,
        HistoryCalendar calendar, CancellationToken cancellationToken) => WritePeriodAsync(vehicleId, null, null, input, context, ownership, calendar, cancellationToken);

    private static Task<IResult> UpdatePeriodAsync(Guid vehicleId, Guid id, OwnershipInput input, HttpContext context, OwnershipService ownership,
        HistoryCalendar calendar, CancellationToken cancellationToken)
    {
        if (ReadVersion(context, "ownership_version_required", "invalid_ownership_version", out var version) is { } invalid)
            return Task.FromResult(invalid);
        return WritePeriodAsync(vehicleId, id, version, input, context, ownership, calendar, cancellationToken);
    }

    private static async Task<IResult> WritePeriodAsync(Guid vehicleId, Guid? id, Guid? version, OwnershipInput input,
        HttpContext context, OwnershipService ownership, HistoryCalendar calendar, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        try
        {
            var result = await ownership.WritePeriodAsync(userId, vehicleId, id, version, input.ToProfile(), input.ConfirmTransitionFromPeriodId,
                input.ConfirmTransitionToPeriodId, cancellationToken);
            if (result is null)
                return Results.NotFound();
            var period = result.Details.Period;
            SetVersionHeaders(context, period.Version);
            var response = Detail(result.Details, calendar.Today, result.Warnings);
            return id is null ? Results.Created($"/api/v1/vehicles/{vehicleId}/ownership-periods/{period.Id}", response) : Results.Ok(response);
        }
        catch (OwnershipConflictException conflict)
        {
            return Results.Problem(statusCode: 409, extensions: new Dictionary<string, object?>
            {
                ["code"] = conflict.Code, ["conflictingPeriodId"] = conflict.ConflictingPeriodId,
            });
        }
        catch (HistoryVersionConflictException)
        {
            return Problem(409, "ownership_version_conflict");
        }
        catch (HistoryValidationException invalid)
        {
            return Problem(400, invalid.Code);
        }
        catch (ArgumentException)
        {
            return Problem(400, "invalid_ownership_period");
        }
    }

    private static async Task<IResult> GetReadingAsync(Guid vehicleId, Guid periodId, Guid id, HttpContext context,
        OwnershipService ownership, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var result = await ownership.ReadDetailAsync(userId, vehicleId, periodId, cancellationToken);
        var reading = result?.Readings.SingleOrDefault(row => row.Id == id);
        if (reading is null)
            return Results.NotFound();
        SetVersionHeaders(context, reading.Version);
        return Results.Ok(Reading(reading));
    }

    private static Task<IResult> CreateReadingAsync(Guid vehicleId, Guid periodId, OdometerInput input, HttpContext context,
        OwnershipService ownership, CancellationToken cancellationToken) => WriteReadingAsync(vehicleId, periodId, null, null, input, context, ownership, cancellationToken);

    private static Task<IResult> UpdateReadingAsync(Guid vehicleId, Guid periodId, Guid id, OdometerInput input, HttpContext context,
        OwnershipService ownership, CancellationToken cancellationToken)
    {
        if (ReadVersion(context, "odometer_version_required", "invalid_odometer_version", out var version) is { } invalid)
            return Task.FromResult(invalid);
        return WriteReadingAsync(vehicleId, periodId, id, version, input, context, ownership, cancellationToken);
    }

    private static async Task<IResult> WriteReadingAsync(Guid vehicleId, Guid periodId, Guid? id, Guid? version, OdometerInput input,
        HttpContext context, OwnershipService ownership, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        try
        {
            var result = await ownership.WriteReadingAsync(userId, vehicleId, periodId, id, version, input.ToProfile(), cancellationToken);
            if (result is null)
                return Results.NotFound();
            SetVersionHeaders(context, result.Reading.Version);
            var response = new { Reading = Reading(result.Reading), MileageKm = result.Mileage.Kilometers, result.Mileage.HasReversedReadings };
            return id is null ? Results.Created($"/api/v1/vehicles/{vehicleId}/ownership-periods/{periodId}/odometer-readings/{result.Reading.Id}", response) : Results.Ok(response);
        }
        catch (DuplicateOdometerEndpointException)
        {
            return Problem(409, "duplicate_odometer_endpoint");
        }
        catch (HistoryVersionConflictException)
        {
            return Problem(409, "odometer_version_conflict");
        }
        catch (HistoryValidationException invalid)
        {
            return Problem(400, invalid.Code);
        }
        catch (ArgumentException)
        {
            return Problem(400, "invalid_odometer_reading");
        }
    }

    private static object Detail(OwnershipDetails details, DateOnly today, IReadOnlyList<string> warnings)
    {
        var period = details.Period;
        var mileage = OwnershipMileage.Calculate(period, details.Readings, today);
        return new
        {
            period.Id, period.VehicleId, period.Version, From = HistoricalDateInput.From(period.From), Until = HistoricalDateInput.From(period.Until),
            Status = period.IsCurrentOn(today) ? nameof(OwnershipStatus.Current) : nameof(OwnershipStatus.Ended), RecordedStatus = period.Status.ToString(),
            Type = period.Type?.ToString(), period.OtherDescription, period.TransitionFromPeriodId, period.TransitionOn,
            MileageKm = mileage.Kilometers, mileage.HasReversedReadings, Readings = details.Readings.Select(Reading), Warnings = warnings,
        };
    }

    private static object Reading(OdometerReading reading) => new
    {
        reading.Id, reading.OwnershipPeriodId, reading.Version, reading.Kilometers,
        Kind = reading.Kind.ToString(), Date = HistoricalDateInput.From(reading.Date),
    };

    private static T ParseEnum<T>(string text, string code) where T : struct, Enum =>
        Enum.GetNames<T>().Contains(text, StringComparer.Ordinal) && Enum.TryParse<T>(text, out var value)
            ? value : throw new HistoryValidationException(code);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed record OwnershipInput
    {
        public HistoricalDateInput? From { get; init; }
        public HistoricalDateInput? Until { get; init; }
        public required string Status { get; init; }
        public string? Type { get; init; }
        public string? OtherDescription { get; init; }
        public Guid? ConfirmTransitionFromPeriodId { get; init; }
        public Guid? ConfirmTransitionToPeriodId { get; init; }

        public OwnershipProfile ToProfile() => new()
        {
            From = From?.ToHistoricalDate(), Until = Until?.ToHistoricalDate(),
            Status = ParseEnum<OwnershipStatus>(Status, "invalid_ownership_status"),
            Type = Type is null ? null : ParseEnum<OwnershipType>(Type, "invalid_ownership_type"), OtherDescription = OtherDescription,
        };
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed record OdometerInput
    {
        public required decimal Kilometers { get; init; }
        public required string Kind { get; init; }
        public HistoricalDateInput? Date { get; init; }
        public OdometerReadingProfile ToProfile() => new(Kilometers, ParseEnum<OdometerReadingKind>(Kind, "invalid_odometer_kind"), Date?.ToHistoricalDate());
    }
}
