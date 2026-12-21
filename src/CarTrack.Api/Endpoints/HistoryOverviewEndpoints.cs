using CarTrack.Api.Authentication;
using CarTrack.Api.History;
using CarTrack.Application.History;
using CarTrack.Application.Images;
using CarTrack.Domain.History;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class HistoryOverviewEndpoints
{
    public static void MapHistoryOverviewEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/garage", GarageAsync).RequireAuthorization(CarTrackAuthenticationNames.UserPolicy).Produces<GarageResponse>().ProducesProblem(400);
        endpoints.MapGet("/api/v1/history", TimelineAsync).RequireAuthorization(CarTrackAuthenticationNames.UserPolicy).Produces<TimelineResponse>().ProducesProblem(400);
    }

    private static async Task<IResult> GarageAsync(HttpContext context, IHistoryOverviewStore store, HistoryCalendar calendar, IMainVehicleImages images,
        bool? current, string? type, int? page, int? limit, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var pageNumber = page ?? 1;
        var size = limit ?? 25;
        if (!IsValidPagination(pageNumber, size))
            return Problem(400, "invalid_pagination");
        if (!TryCategory<OwnershipType>(type, out var ownershipType))
            return Problem(400, "invalid_ownership_type");
        var today = calendar.Today;
        var result = await store.ReadGarageAsync(userId, today, current, ownershipType, (pageNumber - 1) * size, size, cancellationToken);
        var mainImages = await images.ReadAsync(userId, result.Vehicles.Select(row => row.Vehicle.Id).ToArray(), cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new GarageResponse(pageNumber, size, result.Total, result.Vehicles.Select(row => new GarageVehicleResponse(
            row.Vehicle.Id, row.Vehicle.ManufacturerName, row.Vehicle.ModelName, row.Vehicle.Nickname, row.Vehicle.VehicleType,
            row.Vehicle.BuildYear, row.Vehicle.ModelYear, row.Plate, mainImages.TryGetValue(row.Vehicle.Id, out var imageId) ? imageId : null,
            row.Periods.Any(period => period.IsCurrentOn(today)), row.Periods.Select(period => new GaragePeriod(period.Id,
                HistoricalDateInput.From(period.From), HistoricalDateInput.From(period.Until), period.IsCurrentOn(today), period.Type?.ToString(), period.OtherDescription))))));
    }

    private static async Task<IResult> TimelineAsync(HttpContext context, IHistoryOverviewStore store, HistoryCalendar calendar, IMainVehicleImages images,
        string? usageType, bool? dated, int? page, int? limit, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var pageNumber = page ?? 1;
        var size = limit ?? 25;
        if (!IsValidPagination(pageNumber, size))
            return Problem(400, "invalid_pagination");
        if (!TryCategory<DrivingUsageType>(usageType, out var usage))
            return Problem(400, "invalid_driving_usage_type");
        var today = calendar.Today;
        var result = await store.ReadTimelineAsync(userId, today, usage, dated, (pageNumber - 1) * size, size, cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        var mainImages = await images.ReadAsync(userId, result.Entries.Select(row => row.VehicleId).ToArray(), cancellationToken);
        return Results.Ok(new TimelineResponse(pageNumber, size, result.Total, result.Entries.Select(row => TimelineEntry(row, today,
            mainImages.TryGetValue(row.VehicleId, out var imageId) ? imageId : null))));
    }

    private static TimelineEntryResponse TimelineEntry(TimelineEntry row, DateOnly today, Guid? mainImageId)
    {
        var start = row.StartYear is { } startYear ? new HistoricalDate(startYear, row.StartMonth, row.StartDay) : null;
        var end = row.EndYear is { } endYear ? new HistoricalDate(endYear, row.EndMonth, row.EndDay) : null;
        var current = row.OwnershipStatus == nameof(OwnershipStatus.Current) && (start is null || start.Earliest <= today) &&
            (end is null || end.Latest >= today);
        return new(row.Id, row.VehicleId, row.ManufacturerName, row.ModelName, row.Nickname, row.Plate, mainImageId,
            row.IsDrivingEvent ? "driving" : "ownership", HistoricalDateInput.From(start), HistoricalDateInput.From(end), row.OtherDescription,
            row.AnchorYear is not null, row.UsageType, row.OwnershipType,
            row.IsDrivingEvent ? null : current ? nameof(OwnershipStatus.Current) : nameof(OwnershipStatus.Ended),
            row.IsDrivingEvent ? DrivingDistance.FromInput(row.StartOdometerKm, row.EndOdometerKm, row.ManualDistanceKm).Kilometers : null,
            row.TransitionFromPeriodId, row.TransitionOn);
    }

    private sealed record GaragePeriod(Guid Id, HistoricalDateInput? From, HistoricalDateInput? Until, bool Current, string? Type, string? OtherDescription);
    private sealed record GarageVehicleResponse(Guid Id, string ManufacturerName, string ModelName, string? Nickname, string? VehicleType,
        int? BuildYear, int? ModelYear, CurrentPlateSummary? Plate, Guid? MainImageId, bool Current, IEnumerable<GaragePeriod> Periods);
    private sealed record GarageResponse(int Page, int Limit, long Total, IEnumerable<GarageVehicleResponse> Vehicles);
    private sealed record TimelineEntryResponse(Guid Id, Guid VehicleId, string ManufacturerName, string ModelName, string? Nickname,
        CurrentPlateSummary? Plate, Guid? MainImageId, string Kind, HistoricalDateInput? Start, HistoricalDateInput? End, string? OtherDescription,
        bool Dated, string? UsageType, string? OwnershipType, string? OwnershipStatus, decimal? DistanceKm, Guid? TransitionFromPeriodId, DateOnly? TransitionOn);
    private sealed record TimelineResponse(int Page, int Limit, long Total, IEnumerable<TimelineEntryResponse> Entries);

    private static bool TryCategory<T>(string? text, out T? value) where T : struct, Enum
    {
        value = null;
        if (text is null)
            return true;
        if (!Enum.GetNames<T>().Contains(text, StringComparer.Ordinal) || !Enum.TryParse<T>(text, out var parsed))
            return false;
        value = parsed;
        return true;
    }
}
