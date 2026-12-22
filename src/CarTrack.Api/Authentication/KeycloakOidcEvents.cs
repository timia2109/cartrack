using System.Security.Claims;
using CarTrack.Application.Authentication;
using CarTrack.Application.Users;
using CarTrack.Infrastructure.Persistence;
using CarTrack.Infrastructure.Persistence.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;

namespace CarTrack.Api.Authentication;

internal sealed class KeycloakOidcEvents(
    KeycloakTokenClient tokens,
    IUserProvisioner users,
    UserSessionService sessions,
    CarTrackDbContext db,
    IOptions<CarTrackSessionOptions> sessionOptions,
    IOptions<AppOriginOptions> appOrigin,
    IOptions<KeycloakOptions> keycloak,
    TimeProvider timeProvider,
    ILogger<KeycloakOidcEvents> logger) : OpenIdConnectEvents
{
    private static readonly object LoginCandidateKey = new();

    public override Task RedirectToIdentityProvider(RedirectContext context)
    {
        context.ProtocolMessage.RedirectUri = new Uri(new Uri(appOrigin.Value.PublicUrl), context.Options.CallbackPath).AbsoluteUri;
        return Task.CompletedTask;
    }

    public override Task RedirectToIdentityProviderForSignOut(RedirectContext context)
    {
        context.ProtocolMessage.ClientId = keycloak.Value.ClientId;
        context.ProtocolMessage.IdTokenHint = null;
        context.ProtocolMessage.PostLogoutRedirectUri = new Uri(new Uri(appOrigin.Value.PublicUrl),
            context.Options.SignedOutCallbackPath).AbsoluteUri;
        return Task.CompletedTask;
    }

    public override Task TokenValidated(TokenValidatedContext context)
    {
        var response = context.TokenEndpointResponse;
        var subject = context.Principal?.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(context.SecurityToken.Issuer) || string.IsNullOrWhiteSpace(subject) ||
            string.IsNullOrWhiteSpace(response?.AccessToken) || string.IsNullOrWhiteSpace(response.RefreshToken))
        {
            context.Fail("Required login tokens or identity claims are missing.");
            return Task.CompletedTask;
        }

        // Additional OIDC protocol validation (including nonce) happens after this event.
        // Keep the tokens only in the current request until TicketReceived is invoked.
        context.HttpContext.Items[LoginCandidateKey] = new LoginCandidate(context.SecurityToken.Issuer, subject,
            context.Principal?.FindFirstValue("name"), context.Principal?.FindFirstValue("preferred_username"), response.AccessToken, response.RefreshToken);
        return Task.CompletedTask;
    }

    public override async Task TicketReceived(TicketReceivedContext context)
    {
        if (!context.HttpContext.Items.Remove(LoginCandidateKey, out var value) || value is not LoginCandidate login)
        {
            context.HandleResponse();
            await RejectAsync(context.HttpContext, 401, "authentication_failed");
            return;
        }

        var cancellationToken = context.HttpContext.RequestAborted;
        var roles = await tokens.ValidateAccessTokenAsync(login.AccessToken, login.Issuer, login.Subject, cancellationToken);
        if (roles is null || !roles.Contains(sessionOptions.Value.UserRole, StringComparer.Ordinal))
        {
            if (roles is not null)
                logger.LogWarning("Keycloak login rejected: required CarTrack client user role is missing.");
            context.HandleResponse();
            await RejectAsync(context.HttpContext, 403, "access_denied");
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = await users.ProvisionAsync(login.Issuer, login.Subject, login.DisplayName,
            timeProvider.GetUtcNow(), cancellationToken, login.UserName);
        var session = await sessions.CreateAsync(user.Id, login.RefreshToken, roles, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        context.Principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(CarTrackAuthenticationNames.SessionIdClaim, session.Id.ToString())],
            CarTrackAuthenticationNames.Cookie));
        context.Properties = new AuthenticationProperties
        {
            IsPersistent = true,
            IssuedUtc = timeProvider.GetUtcNow(),
            ExpiresUtc = session.AbsoluteExpiry,
        };
        context.ReturnUri = "/";
    }

    public override Task RemoteFailure(RemoteFailureContext context)
    {
        logger.LogWarning("OIDC authentication failed ({FailureType}).", context.Failure?.GetType().Name);
        context.HandleResponse();
        return RejectAsync(context.HttpContext, 401, "authentication_failed");
    }

    public override Task AuthenticationFailed(AuthenticationFailedContext context)
    {
        logger.LogWarning("OIDC authentication failed ({FailureType}).", context.Exception.GetType().Name);
        context.HandleResponse();
        return RejectAsync(context.HttpContext, 401, "authentication_failed");
    }

    private static Task RejectAsync(HttpContext context, int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code })
            .ExecuteAsync(context);

    private sealed class LoginCandidate(string issuer, string subject, string? displayName, string? userName, string accessToken, string refreshToken)
    {
        public string Issuer { get; } = issuer;
        public string Subject { get; } = subject;
        public string? DisplayName { get; } = displayName;
        public string? UserName { get; } = userName;
        public string AccessToken { get; } = accessToken;
        public string RefreshToken { get; } = refreshToken;
    }
}
