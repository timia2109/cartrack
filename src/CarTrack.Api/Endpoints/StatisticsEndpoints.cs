using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Application.History;
using CarTrack.Application.Statistics;
using CarTrack.Domain.History;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class StatisticsEndpoints
{
    public static void MapStatisticsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/statistics").RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        group.MapGet("", (HttpContext context, IPersonalStatisticsStore store, HistoryCalendar calendar, CancellationToken cancellationToken) =>
            QueryAsync(new FilterInput(), context, store, calendar, cancellationToken)).Produces<PersonalStatistics>();
        group.MapPost("/query", QueryAsync).Produces<PersonalStatistics>().ProducesProblem(400);
    }

    private static async Task<IResult> QueryAsync(FilterInput input, HttpContext context, IPersonalStatisticsStore store, HistoryCalendar calendar,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        if (input.FromYear is < 1 or > 9999 || input.UntilYear is < 1 or > 9999 || input.FromYear > input.UntilYear ||
            input.Manufacturer is { Length: > 240 } || input.VehicleType is { Length: > 240 } ||
            !TryCategory<DrivingUsageType>(input.UsageType, out var usage) || !TryCategory<StatisticsOwnershipScope>(input.OwnershipScope, out var scope))
            return Problem(400, "invalid_statistics_filter");
        var filter = new StatisticsFilter(input.FromYear, input.UntilYear, input.Manufacturer, input.VehicleType, usage, scope ?? StatisticsOwnershipScope.All);
        var snapshot = await store.ReadAsync(userId, cancellationToken);
        var result = PersonalStatisticsCalculator.Calculate(snapshot, filter, calendar.Today);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(result);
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

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record FilterInput
    {
        public int? FromYear { get; init; }
        public int? UntilYear { get; init; }
        public string? Manufacturer { get; init; }
        public string? VehicleType { get; init; }
        public string? UsageType { get; init; }
        public string? OwnershipScope { get; init; }
    }
}
