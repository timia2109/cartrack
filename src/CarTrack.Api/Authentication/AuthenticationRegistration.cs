using System.Net;
using CarTrack.Application.Authentication;
using CarTrack.Infrastructure.Persistence.Authentication;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace CarTrack.Api.Authentication;

internal static class AuthenticationRegistration
{
    public static IServiceCollection AddCarTrackAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<KeycloakOptions>()
            .Bind(configuration.GetSection("Authentication"))
            .Validate(options => !string.IsNullOrWhiteSpace(options.ClientId), "Authentication__ClientId is required.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.ClientSecret), "Authentication__ClientSecret is required.")
            .Validate(options => ValidAuthority(options.Authority),
                "Authentication__Authority must be a valid HTTPS issuer URL.")
            .ValidateOnStart();
        services.AddOptions<AppOriginOptions>()
            .Bind(configuration.GetSection("App"))
            .Validate<IHostEnvironment>((options, environment) => ValidPublicOrigin(options, environment),
                "App__PublicUrl must be an HTTPS origin or an HTTP loopback origin in Development.")
            .Validate(options => options.TrustedProxies.All(address => IPAddress.TryParse(address, out _)) &&
                options.TrustedNetworks.All(network => System.Net.IPNetwork.TryParse(network, out _)),
                "App__TrustedProxies and App__TrustedNetworks must contain IP addresses or CIDR networks.")
            .ValidateOnStart();

        services.AddScoped<KeycloakTokenClient>();
        services.AddScoped<IIdentityProviderSessionClient>(provider => provider.GetRequiredService<KeycloakTokenClient>());
        services.AddScoped<UserSessionService>();
        services.AddScoped<PersonalApiKeyService>();
        services.AddScoped<KeycloakOidcEvents>();
        services.AddScoped<CarTrackCookieEvents>();
        services.AddHttpClient(KeycloakTokenClient.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
            client.MaxResponseContentBufferSize = 1024 * 1024;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

        services.AddAuthentication(options =>
        {
            options.DefaultScheme = CarTrackAuthenticationNames.Selected;
            options.DefaultChallengeScheme = CarTrackAuthenticationNames.Selected;
        })
        .AddPolicyScheme(CarTrackAuthenticationNames.Selected, null, options =>
        {
            options.ForwardDefaultSelector = context => context.Request.Headers.ContainsKey("Authorization")
                ? CarTrackAuthenticationNames.ApiKey : CarTrackAuthenticationNames.Cookie;
        })
        .AddScheme<AuthenticationSchemeOptions, PersonalApiKeyHandler>(CarTrackAuthenticationNames.ApiKey, null)
        .AddCookie(CarTrackAuthenticationNames.Cookie, options =>
        {
            options.Cookie.Name = "__Host-CarTrack.Session";
            options.Cookie.Path = "/";
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.SlidingExpiration = false;
            options.EventsType = typeof(CarTrackCookieEvents);
        })
        .AddOpenIdConnect(CarTrackAuthenticationNames.Oidc, options =>
        {
            options.SignInScheme = CarTrackAuthenticationNames.Cookie;
            options.ResponseType = OpenIdConnectResponseType.Code;
            options.UsePkce = true;
            options.SaveTokens = false;
            options.MapInboundClaims = false;
            options.BackchannelTimeout = TimeSpan.FromSeconds(15);
            options.BackchannelHttpHandler = new HttpClientHandler { AllowAutoRedirect = false };
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("profile");
            options.EventsType = typeof(KeycloakOidcEvents);
        });

        services.AddOptions<CookieAuthenticationOptions>(CarTrackAuthenticationNames.Cookie)
            .Configure<IOptions<AppOriginOptions>, IHostEnvironment>((options, origin, environment) =>
            {
                if (!origin.Value.IsDevelopmentHttp(environment))
                    return;

                options.Cookie.Name = "CarTrack.Dev.Session";
                options.Cookie.SecurePolicy = CookieSecurePolicy.None;
            });

        services.AddOptions<OpenIdConnectOptions>(CarTrackAuthenticationNames.Oidc)
            .Configure<IOptions<KeycloakOptions>, IOptions<AppOriginOptions>, IHostEnvironment>((options, keycloak, origin, environment) =>
            {
                options.Authority = keycloak.Value.Authority.TrimEnd('/');
                options.ClientId = keycloak.Value.ClientId;
                options.ClientSecret = keycloak.Value.ClientSecret;
                options.RequireHttpsMetadata = true;

                if (origin.Value.IsDevelopmentHttp(environment))
                {
                    // A top-level query callback permits Lax cookies on local HTTP without SameSite=None.
                    options.ResponseMode = OpenIdConnectResponseMode.Query;
                    options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.None;
                    options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                    options.NonceCookie.SecurePolicy = CookieSecurePolicy.None;
                    options.NonceCookie.SameSite = SameSiteMode.Lax;
                }
            });

        services.AddAuthorization(options =>
        {
            var roles = configuration.GetSection("Authentication").Get<CarTrackSessionOptions>() ?? new();
            options.AddPolicy(CarTrackAuthenticationNames.UserPolicy,
                policy => policy.RequireAuthenticatedUser().RequireRole(roles.UserRole));
            options.AddPolicy(CarTrackAuthenticationNames.BrowserPolicy, policy => policy.RequireAuthenticatedUser().RequireRole(roles.UserRole)
                .RequireAssertion(context => context.User.Identity?.AuthenticationType == CarTrackAuthenticationNames.Cookie));
            options.AddPolicy(CarTrackAuthenticationNames.AdminPolicy, policy => policy.RequireAuthenticatedUser().RequireRole(roles.UserRole).RequireRole(roles.AdminRole)
                .RequireAssertion(context => context.User.Identity?.AuthenticationType == CarTrackAuthenticationNames.Cookie));
            options.DefaultPolicy = options.GetPolicy(CarTrackAuthenticationNames.UserPolicy)!;
            options.FallbackPolicy = options.GetPolicy(CarTrackAuthenticationNames.UserPolicy);
        });
        services.AddAntiforgery(options =>
        {
            options.HeaderName = CarTrackAuthenticationNames.CsrfHeader;
            options.Cookie.Name = "__Host-CarTrack.Antiforgery";
            options.Cookie.Path = "/";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });
        services.AddOptions<AntiforgeryOptions>()
            .Configure<IOptions<AppOriginOptions>, IHostEnvironment>((options, origin, environment) =>
            {
                if (!origin.Value.IsDevelopmentHttp(environment))
                    return;

                options.Cookie.Name = "CarTrack.Dev.Antiforgery";
                options.Cookie.SecurePolicy = CookieSecurePolicy.None;
            });
        return services;
    }

    public static void UseCarTrackForwardedHeaders(this WebApplication app)
    {
        var origin = app.Services.GetRequiredService<IOptions<AppOriginOptions>>().Value;
        if (origin.TrustedProxies.Length == 0 && origin.TrustedNetworks.Length == 0)
            return;

        var forwarded = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedProto,
            ForwardLimit = 1,
        };
        forwarded.KnownProxies.Clear();
        forwarded.KnownIPNetworks.Clear();
        foreach (var address in origin.TrustedProxies)
            forwarded.KnownProxies.Add(IPAddress.Parse(address));
        foreach (var network in origin.TrustedNetworks)
            forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));

        app.UseForwardedHeaders(forwarded);
    }

    private static bool ValidAuthority(string authority) =>
        Uri.TryCreate(authority, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps &&
        string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment);

    private static bool ValidPublicOrigin(AppOriginOptions origin, IHostEnvironment environment) =>
        Uri.TryCreate(origin.PublicUrl, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || origin.IsDevelopmentHttp(environment)) &&
        uri.AbsolutePath == "/" && string.IsNullOrEmpty(uri.UserInfo) &&
        string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment);
}
