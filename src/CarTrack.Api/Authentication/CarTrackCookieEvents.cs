using System.Security.Claims;
using CarTrack.Application.Authentication;
using CarTrack.Infrastructure.Persistence.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace CarTrack.Api.Authentication;

internal sealed class CarTrackCookieEvents(UserSessionService sessions) : CookieAuthenticationEvents
{
    public static readonly object SessionAccessKey = new();
    private static readonly object UnavailableKey = new();

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        if (!Guid.TryParse(context.Principal?.FindFirstValue(CarTrackAuthenticationNames.SessionIdClaim), out var sessionId))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CarTrackAuthenticationNames.Cookie);
            return;
        }

        var access = await sessions.ValidateAsync(sessionId, context.HttpContext.RequestAborted);
        if (access.Status == SessionAccessStatus.ProviderUnavailable)
        {
            context.HttpContext.Items[UnavailableKey] = true;
            context.RejectPrincipal();
            return;
        }

        if (access.Status != SessionAccessStatus.Authenticated || access.User is null)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CarTrackAuthenticationNames.Cookie);
            return;
        }

        var claims = new List<Claim>
        {
            new(CarTrackAuthenticationNames.SessionIdClaim, sessionId.ToString()),
            new(ClaimTypes.NameIdentifier, access.User.Id.ToString()),
        };
        if (access.User.DisplayName is not null)
            claims.Add(new Claim(ClaimTypes.Name, access.User.DisplayName));
        claims.AddRange(access.ClientRoles.Select(role => new Claim(ClaimTypes.Role, role)));

        context.ReplacePrincipal(new ClaimsPrincipal(new ClaimsIdentity(claims, CarTrackAuthenticationNames.Cookie)));
        // The richer principal exists for this request only; never renew the cookie with it.
        context.ShouldRenew = false;
        context.HttpContext.Items[SessionAccessKey] = access;
    }

    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        var unavailable = context.HttpContext.Items.ContainsKey(UnavailableKey);
        return Results.Problem(statusCode: unavailable ? 503 : 401,
            extensions: new Dictionary<string, object?> { ["code"] = unavailable ? "identity_provider_unavailable" : "authentication_required" })
            .ExecuteAsync(context.HttpContext);
    }

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context) =>
        Results.Problem(statusCode: 403, extensions: new Dictionary<string, object?> { ["code"] = "access_denied" })
            .ExecuteAsync(context.HttpContext);
}
