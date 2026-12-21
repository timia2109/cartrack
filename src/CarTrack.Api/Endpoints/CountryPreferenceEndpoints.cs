using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Application.Users;
using CarTrack.Domain.Plates;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class CountryPreferenceEndpoints
{
    public static void MapCountryPreferenceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/reference/countries", () => Results.Ok(CountryCodes.All)).Produces<string[]>()
            .RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        endpoints.MapPut("/api/v1/me/preferences/plate-country", SetCountryAsync).Produces(204).ProducesProblem(400)
            .RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
    }

    private static async Task<IResult> SetCountryAsync(CountryInput input, HttpContext context, IUserPreferences preferences, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        if (input.CountryCode is not null && !CountryCodes.IsValid(input.CountryCode))
            return Problem(400, "invalid_country_code");
        context.Response.Headers.CacheControl = "no-store";
        return await preferences.SetPlateCountryAsync(userId, input.CountryCode, cancellationToken) ? Results.NoContent() : Results.Unauthorized();
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record CountryInput
    {
        public required string? CountryCode { get; init; }
    }
}
