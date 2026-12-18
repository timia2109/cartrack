using System.Security.Claims;
using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Application.Authentication;
using CarTrack.Application.History;
using CarTrack.Application.Users;
using CarTrack.Domain.Users;
using CarTrack.Infrastructure.Persistence.Authentication;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace CarTrack.Api.Endpoints;

internal static class AuthenticationEndpoints
{
    public static void MapAuthenticationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var auth = endpoints.MapGroup("/auth");
        auth.MapGet("/login", () => Results.Challenge(new AuthenticationProperties { RedirectUri = "/" },
            [CarTrackAuthenticationNames.Oidc])).AllowAnonymous();
        auth.MapGet("/csrf", GetCsrfToken).RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        auth.MapPost("/logout", LogoutAsync).RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        endpoints.MapGet("/api/v1/me", GetMe).RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        endpoints.MapPatch("/api/v1/me/preferences", SetLanguageAsync).RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        endpoints.MapPatch("/api/v1/me/preferences/theme", SetThemeAsync).RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
    }

    private static async Task<IResult> SetLanguageAsync(HttpContext context, ChangeLanguageRequest request,
        IUserPreferences preferences, CancellationToken cancellationToken)
    {
        if (context.Items[CarTrackCookieEvents.SessionAccessKey] is not SessionAccess { User: { } user })
            return Results.Unauthorized();

        if (!CarTrackUser.IsSupportedLanguage(request.Language))
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest,
                extensions: new Dictionary<string, object?> { ["code"] = "invalid_language" });

        context.Response.Headers.CacheControl = "no-store";
        return await preferences.SetLanguageAsync(user.Id, request.Language, cancellationToken)
            ? Results.NoContent() : Results.Unauthorized();
    }

    private static async Task<IResult> SetThemeAsync(HttpContext context, ChangeThemeRequest request,
        IUserPreferences preferences, CancellationToken cancellationToken)
    {
        if (context.Items[CarTrackCookieEvents.SessionAccessKey] is not SessionAccess { User: { } user })
            return Results.Unauthorized();

        if (!Enum.GetNames<UserTheme>().Contains(request.Theme, StringComparer.Ordinal) ||
            !Enum.TryParse<UserTheme>(request.Theme, out var theme))
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest,
                extensions: new Dictionary<string, object?> { ["code"] = "invalid_theme" });

        context.Response.Headers.CacheControl = "no-store";
        return await preferences.SetThemeAsync(user.Id, theme, cancellationToken)
            ? Results.NoContent() : Results.Unauthorized();
    }

    private static IResult GetMe(HttpContext context, IOptions<CarTrackSessionOptions> options, HistoryCalendar calendar)
    {
        if (context.Items[CarTrackCookieEvents.SessionAccessKey] is not SessionAccess { User: { } user })
            return Results.Unauthorized();

        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new
        {
            user.Id,
            user.DisplayName,
            user.Language,
            Theme = user.Theme.ToString(),
            user.DefaultPlateCountryCode,
            Today = calendar.Today,
            IsAdmin = context.User.IsInRole(options.Value.AdminRole),
        });
    }

    private static IResult GetCsrfToken(HttpContext context, IAntiforgery antiforgery)
    {
        var token = antiforgery.GetAndStoreTokens(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new { token.RequestToken });
    }

    private static async Task<IResult> LogoutAsync(HttpContext context, IAntiforgery antiforgery,
        UserSessionService sessions, CancellationToken cancellationToken)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(context);
        }
        catch (AntiforgeryValidationException)
        {
            return Results.Problem(statusCode: 400,
                extensions: new Dictionary<string, object?> { ["code"] = "csrf_invalid" });
        }

        if (!Guid.TryParse(context.User.FindFirstValue(CarTrackAuthenticationNames.SessionIdClaim), out var sessionId))
            return Results.Unauthorized();

        await sessions.EndAsync(sessionId, cancellationToken);
        return Results.SignOut(new AuthenticationProperties { RedirectUri = "/" },
            [CarTrackAuthenticationNames.Cookie, CarTrackAuthenticationNames.Oidc]);
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record ChangeThemeRequest
    {
        public required string? Theme { get; init; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record ChangeLanguageRequest
    {
        public required string? Language { get; init; }
    }
}
