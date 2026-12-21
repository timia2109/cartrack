namespace CarTrack.Api.Authentication;

internal static class CarTrackAuthenticationNames
{
    public const string Selected = "CarTrackSelected";
    public const string ApiKey = "CarTrackApiKey";
    public const string BrowserPolicy = "CarTrackBrowser";
    public const string Cookie = "CarTrackCookie";
    public const string Oidc = "Keycloak";
    public const string UserPolicy = "CarTrackUser";
    public const string AdminPolicy = "CarTrackAdmin";
    public const string SessionIdClaim = "cartrack:session_id";
    public const string CsrfHeader = "X-CSRF-TOKEN";
}
