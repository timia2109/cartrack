using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using CarTrack.Application.Images;
using CarTrack.Domain.Images;

namespace CarTrack.VehicleImages;

public sealed partial class WikimediaImageProvider(HttpClient http, VehicleImageOptions options, IVehicleImageProcessor processor)
{
    private const string WikidataApi = "https://www.wikidata.org/w/api.php";
    private const string CommonsApi = "https://commons.wikimedia.org/w/api.php";
    private const int JsonLimit = 2_000_000;
    private const int PreviewLimit = 1_000_000;
    private const int CandidateLimit = 6;
    private const string Changes = "Orientation corrected when required; resized and converted to WebP; embedded metadata removed.";

    public async Task<IReadOnlyList<WikimediaPreview>> SearchAsync(string publicQuery, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(25));
        try
        {
            var images = new List<WikimediaImage>();
            try
            {
                var fileTitles = await FindWikidataFilesAsync(publicQuery, timeout.Token);
                if (fileTitles.Length > 0)
                    images.AddRange(await FilesAsync(fileTitles, timeout.Token));
            }
            catch (VehicleImageException exception) when (exception.Code == "wikimedia_unavailable")
            {
                // Commons search can still return useful results when Wikidata is temporarily unavailable.
            }
            if (images.Count < CandidateLimit)
            {
                try
                {
                    using var results = await JsonAsync(CommonsApi, new()
                    {
                        ["action"] = "query", ["generator"] = "search", ["gsrsearch"] = publicQuery,
                        ["gsrnamespace"] = "6", ["gsrlimit"] = "12", ["prop"] = "imageinfo",
                        ["iiprop"] = "url|size|mime|extmetadata|sha1", ["iiurlwidth"] = "400",
                    }, timeout.Token);
                    images.AddRange(ParseImages(results.RootElement));
                }
                catch (VehicleImageException exception) when (exception.Code == "wikimedia_unavailable" && images.Count > 0) { }
            }
            var output = new List<WikimediaPreview>();
            foreach (var image in images.DistinctBy(image => image.Title).Take(CandidateLimit))
                output.Add(new WikimediaPreview(image, await PreviewAsync(image, timeout.Token)));
            return output;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new VehicleImageException("wikimedia_unavailable");
        }
    }

    public async Task<WikimediaImage> ResolveAsync(string title, string sha1, CancellationToken cancellationToken)
    {
        var images = await FilesAsync([title], cancellationToken);
        var image = images.SingleOrDefault(image => image.Title == title && image.Sha1 == sha1);
        return image ?? throw new VehicleImageException("wikimedia_selection_changed");
    }

    public async Task<byte[]> DownloadAsync(WikimediaImage image, CancellationToken cancellationToken)
    {
        var data = await ReadAsync(image.Download, options.MaxUploadBytes, cancellationToken);
        // MediaWiki exposes the original file's SHA-1 for checking the selected revision.
        if (!string.Equals(Convert.ToHexStringLower(SHA1.HashData(data)), image.Sha1, StringComparison.Ordinal))
            throw new VehicleImageException("wikimedia_selection_changed");
        return data;
    }

    private async Task<string[]> FindWikidataFilesAsync(string query, CancellationToken cancellationToken)
    {
        using var matches = await JsonAsync(WikidataApi, new()
        {
            ["action"] = "wbsearchentities", ["search"] = query, ["language"] = "en", ["type"] = "item", ["limit"] = "5",
        }, cancellationToken);
        if (!matches.RootElement.TryGetProperty("search", out var search) || search.ValueKind != JsonValueKind.Array) return [];
        var ids = search.EnumerateArray().Select(value => Text(value, "id")).OfType<string>()
            .Where(id => id.Length <= 24 && WikidataId().IsMatch(id)).Take(5).ToArray();
        if (ids.Length == 0) return [];
        using var items = await JsonAsync(WikidataApi, new()
        {
            ["action"] = "wbgetentities", ["ids"] = string.Join('|', ids), ["props"] = "claims",
        }, cancellationToken);
        if (!items.RootElement.TryGetProperty("entities", out var entities) || entities.ValueKind != JsonValueKind.Object) return [];
        var titles = new List<string>();
        foreach (var entity in entities.EnumerateObject())
        {
            if (!TryPath(entity.Value, out var claims, "claims", "P18") || claims.ValueKind != JsonValueKind.Array) continue;
            foreach (var claim in claims.EnumerateArray())
            {
                if (TryPath(claim, out var value, "mainsnak", "datavalue", "value") && value.ValueKind == JsonValueKind.String &&
                    value.GetString() is { Length: > 0 and <= 240 } title && !title.Contains('|'))
                    titles.Add("File:" + title);
            }
        }
        return titles.Distinct().Take(CandidateLimit).ToArray();
    }

    private async Task<WikimediaImage[]> FilesAsync(string[] titles, CancellationToken cancellationToken)
    {
        using var result = await JsonAsync(CommonsApi, new()
        {
            ["action"] = "query", ["titles"] = string.Join('|', titles), ["prop"] = "imageinfo",
            ["iiprop"] = "url|size|mime|extmetadata|sha1", ["iiurlwidth"] = "400",
        }, cancellationToken);
        return ParseImages(result.RootElement).ToArray();
    }

    private IEnumerable<WikimediaImage> ParseImages(JsonElement root)
    {
        if (!TryPath(root, out var pages, "query", "pages") || pages.ValueKind != JsonValueKind.Array) yield break;
        foreach (var page in pages.EnumerateArray())
        {
            if (Text(page, "title") is not { Length: > 5 and <= 250 } title || !title.StartsWith("File:", StringComparison.Ordinal) ||
                title.Contains('|') || !page.TryGetProperty("imageinfo", out var list) || list.ValueKind != JsonValueKind.Array ||
                list.GetArrayLength() == 0) continue;
            var info = list[0];
            if (info.ValueKind != JsonValueKind.Object || Text(info, "mime") is not ("image/jpeg" or "image/png" or "image/webp" or "image/heic") ||
                !info.TryGetProperty("size", out var size) || size.ValueKind != JsonValueKind.Number || !size.TryGetInt64(out var length) || length <= 0 || length > options.MaxUploadBytes ||
                !info.TryGetProperty("width", out var width) || width.ValueKind != JsonValueKind.Number || !width.TryGetInt32(out var w) ||
                !info.TryGetProperty("height", out var height) || height.ValueKind != JsonValueKind.Number || !height.TryGetInt32(out var h) ||
                w <= 0 || h <= 0 || (long)w * h > options.MaxInputPixels ||
                Text(info, "sha1") is not { Length: > 0 and <= 40 } sha1 || !HexHash().IsMatch(sha1) ||
                !TryMediaUri(Text(info, "url"), thumbnail: false, out var download) ||
                !TrySourceUri(Text(info, "descriptionurl"), out var source) ||
                !info.TryGetProperty("extmetadata", out var metadata) ||
                !WikimediaLicense.TryNormalize(Metadata(metadata, "LicenseShortName"), Metadata(metadata, "LicenseUrl"), out var license, out var licenseUrl) ||
                Plain(Metadata(metadata, "Artist")) is not { Length: > 0 } artist ||
                Plain(Metadata(metadata, "Restrictions")) is { Length: > 0 }) continue;
            TryMediaUri(Text(info, "thumburl"), thumbnail: true, out var thumb);
            var attributionText = Metadata(metadata, "Attribution");
            var creditText = Metadata(metadata, "Credit");
            if (attributionText?.Length > 8000 || creditText?.Length > 8000 || Metadata(metadata, "Artist")?.Length > 8000) continue;
            var credit = string.Join(" · ", new[] { Plain(attributionText), Plain(creditText) }.OfType<string>().Distinct());
            var attribution = new WikimediaAttribution(title, source!.AbsoluteUri, artist, license, licenseUrl, credit.Length == 0 ? null : credit, Changes);
            yield return new WikimediaImage(title, sha1, download!, thumb, attribution);
        }
    }

    private async Task<string?> PreviewAsync(WikimediaImage image, CancellationToken cancellationToken)
    {
        if (image.Thumbnail is null) return null;
        try
        {
            var bytes = await ReadAsync(image.Thumbnail, PreviewLimit, cancellationToken);
            var processed = await processor.ProcessAsync(bytes, cancellationToken);
            return $"data:image/webp;base64,{Convert.ToBase64String(processed.ThumbnailWebp)}";
        }
        catch (VehicleImageException) { return null; }
    }

    private async Task<JsonDocument> JsonAsync(string endpoint, Dictionary<string, string> parameters, CancellationToken cancellationToken)
    {
        parameters["format"] = "json";
        parameters["formatversion"] = "2";
        var url = endpoint + "?" + string.Join('&', parameters.Select(item => $"{Uri.EscapeDataString(item.Key)}={Uri.EscapeDataString(item.Value)}"));
        try
        {
            var document = JsonDocument.Parse(await ReadAsync(new Uri(url), JsonLimit, cancellationToken));
            if (document.RootElement.ValueKind == JsonValueKind.Object && !document.RootElement.TryGetProperty("error", out _)) return document;
            document.Dispose();
            throw new VehicleImageException("wikimedia_unavailable");
        }
        catch (JsonException) { throw new VehicleImageException("wikimedia_unavailable"); }
    }

    private async Task<byte[]> ReadAsync(Uri url, int limit, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        try
        {
            using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode) throw new VehicleImageException("wikimedia_unavailable");
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            return await LimitedImageRead.ReadAsync(stream, limit, response.Content.Headers.ContentLength, timeout.Token);
        }
        catch (HttpRequestException) { throw new VehicleImageException("wikimedia_unavailable"); }
        catch (IOException) { throw new VehicleImageException("wikimedia_unavailable"); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { throw new VehicleImageException("wikimedia_unavailable"); }
    }

    private static string? Text(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    private static string? Metadata(JsonElement metadata, string property) =>
        TryPath(metadata, out var value, property, "value") && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool TryPath(JsonElement element, out JsonElement value, params string[] path)
    {
        value = element;
        foreach (var property in path)
            if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty(property, out value)) return false;
        return true;
    }

    private static string? Plain(string? text)
    {
        if (text is null) return null;
        var normalized = WebUtility.HtmlDecode(HtmlTag().Replace(text, " ")).Trim();
        return normalized.Length == 0 ? null : normalized;
    }

    private static bool TryMediaUri(string? value, bool thumbnail, out Uri? uri)
    {
        const string commons = "/wikipedia/commons/";
        const string thumbs = commons + "thumb/";
        // Commons now serves thumbnails from thumb.wikimedia.org; the former upload
        // host remains valid for thumbnail paths and is required for original files.
        var valid = thumbnail
            ? TryUri(value, "thumb.wikimedia.org", thumbs, out uri) || TryUri(value, "upload.wikimedia.org", thumbs, out uri)
            : TryUri(value, "upload.wikimedia.org", commons, out uri) && !uri!.AbsolutePath.StartsWith(thumbs, StringComparison.Ordinal);
        if (!valid)
        {
            uri = null;
            return false;
        }
        // The current Commons imageinfo API includes marketing parameters on original
        // and thumbnail URLs. The media path identifies the file; these parameters are
        // unnecessary for downloading it and must not be forwarded.
        if (uri!.Query.Length != 0)
        {
            var parameters = uri.Query[1..].Split('&');
            if (parameters.Any(parameter => parameter.Split('=', 2)[0] is not ("utm_source" or "utm_campaign" or "utm_content")))
            {
                uri = null;
                return false;
            }
            uri = new UriBuilder(uri) { Query = "" }.Uri;
        }
        return true;
    }

    private static bool TrySourceUri(string? value, out Uri? uri)
    {
        if (TryUri(value, "commons.wikimedia.org", "/wiki/File:", out uri) && uri!.Query.Length == 0)
            return true;
        uri = null;
        return false;
    }

    private static bool TryUri(string? value, string host, string path, out Uri? uri)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out uri) && uri.Scheme == "https" && uri.Host == host && uri.IsDefaultPort &&
            uri.UserInfo.Length == 0 && uri.Fragment.Length == 0 && uri.AbsolutePath.StartsWith(path, StringComparison.Ordinal))
            return true;
        uri = null;
        return false;
    }

    [GeneratedRegex("^Q[0-9]+$", RegexOptions.CultureInvariant)]
    private static partial Regex WikidataId();
    [GeneratedRegex("^[a-f0-9]{40}$", RegexOptions.CultureInvariant)]
    private static partial Regex HexHash();
    [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex HtmlTag();
}
