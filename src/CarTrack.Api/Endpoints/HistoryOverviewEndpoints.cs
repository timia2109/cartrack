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
        endpoints.MapGet("/api/v1/garage", GarageAsync).RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        endpoints.MapGet("/api/v1/history", TimelineAsync).RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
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
        return Results.Ok(new
        {
            Page = pageNumber, Limit = size, result.Total,
            Vehicles = result.Vehicles.Select(row => new
            {
                row.Vehicle.Id, row.Vehicle.ManufacturerName, row.Vehicle.ModelName, row.Vehicle.Nickname, row.Vehicle.VehicleType,
                row.Vehicle.BuildYear, row.Vehicle.ModelYear, row.Plate,
                MainImageId = mainImages.TryGetValue(row.Vehicle.Id, out var imageId) ? (Guid?)imageId : null,
                Current = row.Periods.Any(period => period.IsCurrentOn(today)),
                Periods = row.Periods.Select(period => new
                {
                    period.Id, From = HistoricalDateInput.From(period.From), Until = HistoricalDateInput.From(period.Until),
                    Current = period.IsCurrentOn(today), Type = period.Type?.ToString(), period.OtherDescription,
                }),
            }),
        });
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
        return Results.Ok(new { Page = pageNumber, Limit = size, result.Total, Entries = result.Entries.Select(row => TimelineEntry(row, today,
            mainImages.TryGetValue(row.VehicleId, out var imageId) ? imageId : null)) });
    }

    private static object TimelineEntry(TimelineEntry row, DateOnly today, Guid? mainImageId)
    {
        var start = row.StartYear is { } startYear ? new HistoricalDate(startYear, row.StartMonth, row.StartDay) : null;
        var end = row.EndYear is { } endYear ? new HistoricalDate(endYear, row.EndMonth, row.EndDay) : null;
        var current = row.OwnershipStatus == nameof(OwnershipStatus.Current) && (start is null || start.Earliest <= today) &&
            (end is null || end.Latest >= today);
        return new
        {
            row.Id, row.VehicleId, row.ManufacturerName, row.ModelName, row.Nickname, row.Plate, MainImageId = mainImageId,
            Kind = row.IsDrivingEvent ? "driving" : "ownership",
            Start = HistoricalDateInput.From(start), End = HistoricalDateInput.From(end), row.OtherDescription,
            Dated = row.AnchorYear is not null, row.UsageType, row.OwnershipType,
            OwnershipStatus = row.IsDrivingEvent ? null : current ? nameof(OwnershipStatus.Current) : nameof(OwnershipStatus.Ended),
            DistanceKm = row.IsDrivingEvent ? DrivingDistance.FromInput(row.StartOdometerKm, row.EndOdometerKm, row.ManualDistanceKm).Kilometers : null,
            row.TransitionFromPeriodId, row.TransitionOn,
        };
    }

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
