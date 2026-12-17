namespace CarTrack.Api.Authentication;

internal sealed class AppOriginOptions
{
    public string PublicUrl { get; set; } = string.Empty;
    public string[] TrustedProxies { get; set; } = [];
    public string[] TrustedNetworks { get; set; } = [];

    public bool IsDevelopmentHttp(IHostEnvironment environment) => environment.IsDevelopment() &&
        Uri.TryCreate(PublicUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;
}
