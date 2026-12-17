namespace CarTrack.Api.Authentication;

internal sealed class AppOriginOptions
{
    public string PublicUrl { get; set; } = string.Empty;
    public string[] TrustedProxies { get; set; } = [];
    public string[] TrustedNetworks { get; set; } = [];
}
