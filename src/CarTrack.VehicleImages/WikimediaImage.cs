using CarTrack.Domain.Images;

namespace CarTrack.VehicleImages;

public sealed record WikimediaImage(string Title, string Sha1, Uri Download, Uri? Thumbnail, WikimediaAttribution Attribution);
public sealed record WikimediaPreview(WikimediaImage Image, string? PreviewDataUrl);

public static class WikimediaLicense
{
    private static readonly string[] Versions = ["2.0", "2.5", "3.0", "4.0"];
    private const string CreativeCommons = "creativecommons.org";

    public static bool TryNormalize(string? license, string? url, out string name, out string canonicalUrl)
    {
        name = canonicalUrl = "";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
            !uri.IsDefaultPort || uri.UserInfo.Length != 0 || !string.Equals(uri.Host, CreativeCommons, StringComparison.OrdinalIgnoreCase) ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0)
            return false;
        foreach (var version in Versions)
        {
            foreach (var item in new[] { (Name: "CC BY", Path: "by"), (Name: "CC BY-SA", Path: "by-sa") })
            {
                if (license != $"{item.Name} {version}" || uri.AbsolutePath.TrimEnd('/') != $"/licenses/{item.Path}/{version}") continue;
                name = $"{item.Name} {version}";
                canonicalUrl = $"https://{CreativeCommons}/licenses/{item.Path}/{version}/";
                return true;
            }
        }
        if (license != "CC0" && license != "CC0 1.0" || uri.AbsolutePath.TrimEnd('/') != "/publicdomain/zero/1.0")
            return false;
        name = "CC0 1.0";
        canonicalUrl = $"https://{CreativeCommons}/publicdomain/zero/1.0/";
        return true;
    }
}
