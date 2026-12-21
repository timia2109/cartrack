using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using CarTrack.Application.Authentication;
using CarTrack.Infrastructure.Persistence.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace CarTrack.Api.Authentication;

internal sealed class PersonalApiKeyHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, PersonalApiKeyService keys, IOptions<CarTrackSessionOptions> roles)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization;
        if (header.Count != 1 || !AuthenticationHeaderValue.TryParse(header[0], out var authorization) ||
            !authorization.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase) || authorization.Parameter is not { } secret)
            return AuthenticateResult.Fail("Invalid API credentials.");

        var user = await keys.AuthenticateAsync(secret, Context.RequestAborted);
        if (user is null)
            return AuthenticateResult.Fail("Invalid API credentials.");

        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Role, roles.Value.UserRole),
        ], Scheme.Name);
        Context.Items[AuthenticatedAccount.UserKey] = user;
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = "Bearer";
        Response.Headers.CacheControl = "no-store";
        return Results.Problem(statusCode: 401,
            extensions: new Dictionary<string, object?> { ["code"] = "authentication_required" }).ExecuteAsync(Context);
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.Headers.CacheControl = "no-store";
        return Results.Problem(statusCode: 403,
            extensions: new Dictionary<string, object?> { ["code"] = "access_denied" }).ExecuteAsync(Context);
    }
}
