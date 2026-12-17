using System.Net.Sockets;
using System.Text.Json;
using CarTrack.Application.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace CarTrack.Api.Authentication;

internal sealed class KeycloakTokenClient(
    IOptionsMonitor<OpenIdConnectOptions> oidcOptions,
    IOptions<KeycloakOptions> keycloakOptions,
    IHttpClientFactory clientFactory,
    ILogger<KeycloakTokenClient> logger) : IIdentityProviderSessionClient
{
    public const string HttpClientName = "KeycloakTokenEndpoint";

    public async Task<string[]?> ValidateAccessTokenAsync(
        string accessToken, string issuer, string subject, CancellationToken cancellationToken)
    {
        if (issuer != keycloakOptions.Value.Authority.TrimEnd('/'))
        {
            logger.LogWarning("Keycloak access token rejected: issuer does not match the configured authority.");
            return null;
        }

        var manager = oidcOptions.Get(CarTrackAuthenticationNames.Oidc).ConfigurationManager!;
        var configuration = await manager.GetConfigurationAsync(cancellationToken);
        if (configuration.Issuer != issuer)
        {
            logger.LogWarning("Keycloak access token rejected: discovery issuer does not match the identity issuer.");
            return null;
        }

        var validation = await ValidateAsync(accessToken, issuer, configuration);

        if (validation.Exception is SecurityTokenSignatureKeyNotFoundException)
        {
            manager.RequestRefresh();
            configuration = await manager.GetConfigurationAsync(cancellationToken);
            if (configuration.Issuer != issuer)
            {
                logger.LogWarning("Keycloak access token rejected: refreshed discovery issuer does not match the identity issuer.");
                return null;
            }
            validation = await ValidateAsync(accessToken, issuer, configuration);
        }

        if (!validation.IsValid || validation.SecurityToken is not JsonWebToken token)
        {
            logger.LogWarning("Keycloak access token validation rejected ({FailureType}).", validation.Exception?.GetType().Name ?? "Unknown");
            return null;
        }

        if (token.Subject != subject || token.Issuer != issuer)
        {
            logger.LogWarning("Keycloak access token rejected: access token identity does not match the validated login identity.");
            return null;
        }

        if (!token.TryGetPayloadValue<string>("azp", out var authorizedParty) || authorizedParty != keycloakOptions.Value.ClientId)
        {
            logger.LogWarning("Keycloak access token rejected: authorized party does not match the configured client.");
            return null;
        }

        if (!token.TryGetPayloadValue<JsonElement>("resource_access", out var access) ||
            access.ValueKind != JsonValueKind.Object ||
            !access.TryGetProperty(keycloakOptions.Value.ClientId, out var client) ||
            client.ValueKind != JsonValueKind.Object ||
            !client.TryGetProperty("roles", out var roles) || roles.ValueKind != JsonValueKind.Array)
        {
            logger.LogWarning("Keycloak access token is missing the configured client role claim.");
            return [];
        }

        return roles.EnumerateArray().Where(role => role.ValueKind == JsonValueKind.String)
            .Select(role => role.GetString()!).ToArray();
    }

    public async Task<SessionRenewalResult> RenewAsync(string issuer, string subject, string refreshToken,
        CancellationToken cancellationToken)
    {
        OpenIdConnectConfiguration configuration;
        try
        {
            configuration = await oidcOptions.Get(CarTrackAuthenticationNames.Oidc).ConfigurationManager!
                .GetConfigurationAsync(cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Outcome(SessionRenewalOutcome.TemporarilyUnavailable);
        }

        if (configuration.Issuer != issuer || !Uri.TryCreate(configuration.TokenEndpoint, UriKind.Absolute, out var endpoint))
            return Outcome(SessionRenewalOutcome.Rejected);

        if (endpoint.Scheme != Uri.UriSchemeHttps)
            return Outcome(SessionRenewalOutcome.TemporarilyUnavailable);

        using var client = clientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["client_id"] = keycloakOptions.Value.ClientId,
                ["client_secret"] = keycloakOptions.Value.ClientSecret,
                ["refresh_token"] = refreshToken,
            }),
        };

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception) when (WasNotSent(exception))
        {
            return Outcome(SessionRenewalOutcome.TemporarilyUnavailable);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Outcome(SessionRenewalOutcome.Uncertain);
        }

        using (response)
        {
            try
            {
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
                var payload = document.RootElement;

                if (!response.IsSuccessStatusCode)
                {
                    return ReadString(payload, "error") switch
                    {
                        "invalid_grant" => Outcome(SessionRenewalOutcome.Rejected),
                        "temporarily_unavailable" or "invalid_client" =>
                            Outcome(SessionRenewalOutcome.TemporarilyUnavailable),
                        _ => Outcome(SessionRenewalOutcome.Uncertain),
                    };
                }

                var accessToken = ReadString(payload, "access_token");
                if (string.IsNullOrWhiteSpace(accessToken))
                    return Outcome(SessionRenewalOutcome.Uncertain);

                var roles = await ValidateAccessTokenAsync(accessToken, issuer, subject, cancellationToken);
                if (roles is null)
                    return Outcome(SessionRenewalOutcome.Rejected);

                var newRefreshToken = ReadString(payload, "refresh_token");
                if (newRefreshToken is not null && string.IsNullOrWhiteSpace(newRefreshToken))
                    return Outcome(SessionRenewalOutcome.Uncertain);

                return new SessionRenewalResult
                {
                    Outcome = SessionRenewalOutcome.Succeeded,
                    RefreshToken = newRefreshToken,
                    ClientRoles = roles,
                };
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // A response was received, so replaying the old token would be unsafe.
                return Outcome(SessionRenewalOutcome.Uncertain);
            }
        }
    }

    private Task<TokenValidationResult> ValidateAsync(string token, string issuer,
        OpenIdConnectConfiguration configuration)
    {
        var parameters = new TokenValidationParameters
        {
            ValidIssuer = issuer,
            ValidAudience = keycloakOptions.Value.ClientId,
            IssuerSigningKeys = configuration.SigningKeys,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidateLifetime = true,
            ValidateIssuer = true,
            ValidateAudience = true,
            IgnoreTrailingSlashWhenValidatingAudience = false,
            ValidateIssuerSigningKey = true,
        };
        return new JsonWebTokenHandler().ValidateTokenAsync(token, parameters);
    }

    private static SessionRenewalResult Outcome(SessionRenewalOutcome outcome) => new() { Outcome = outcome };

    private static string? ReadString(JsonElement payload, string key) =>
        payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty(key, out var value) &&
        value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool WasNotSent(HttpRequestException exception) =>
        exception.HttpRequestError == HttpRequestError.NameResolutionError ||
        exception.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionRefused };
}
