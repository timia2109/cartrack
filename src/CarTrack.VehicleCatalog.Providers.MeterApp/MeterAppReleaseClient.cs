using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using CarTrack.Domain.Catalog;

namespace CarTrack.VehicleCatalog.Providers.MeterApp;

public sealed record MeterAppAsset(long Id, string Name, long Size, string? Sha256);

public sealed record MeterAppRelease(long Id, string Tag, MeterAppAsset Manifest, MeterAppAsset Archive)
{
    public const string ManifestName = "datapackage.json";
    public const string ArchiveName = "vehicle-db.csv.tar.gz";

    public CatalogReleaseMetadata ToMetadata() => new(Id, Tag, Manifest.Id, Manifest.Size, Manifest.Sha256,
        Archive.Id, Archive.Size, Archive.Sha256);

    public static MeterAppRelease FromMetadata(CatalogReleaseMetadata metadata) => new(metadata.ReleaseId, metadata.Tag,
        new MeterAppAsset(metadata.ManifestAssetId, ManifestName, metadata.ManifestSize, metadata.ManifestSha256),
        new MeterAppAsset(metadata.ArchiveAssetId, ArchiveName, metadata.ArchiveSize, metadata.ArchiveSha256));
}

public sealed record MeterAppReleaseCheck(MeterAppRelease? Release, string? ETag);

public sealed class MeterAppRateLimitException(DateTimeOffset? retryAt) : Exception("GitHub rate limit reached.")
{
    public DateTimeOffset? RetryAt { get; } = retryAt;
}

public sealed class MeterAppReleaseClient : IDisposable
{
    private const string ManifestName = MeterAppRelease.ManifestName;
    private const string ArchiveName = MeterAppRelease.ArchiveName;
    private readonly HttpClient http;
    private readonly Uri repositoryApi;
    private readonly string? token;
    private readonly TimeProvider timeProvider;

    public MeterAppReleaseClient(HttpClient http, string repository, string? token, TimeProvider timeProvider)
    {
        if (!CatalogSyncOptions.IsValidRepository(repository))
            throw new ArgumentException("GitHub repository must be an owner/name pair.", nameof(repository));

        this.http = http;
        repositoryApi = new Uri($"https://api.github.com/repos/{repository}/releases/");
        this.token = token;
        this.timeProvider = timeProvider;
    }

    public async Task<MeterAppReleaseCheck> CheckLatestAsync(string? etag, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var deadline = CreateDeadline(timeout, cancellationToken);
        try
        {
            using var request = CreateApiRequest(new Uri(repositoryApi, "latest"), "application/vnd.github+json");
            if (etag is not null)
                request.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(etag));

            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (response.StatusCode == HttpStatusCode.NotModified)
                return new MeterAppReleaseCheck(null, response.Headers.ETag?.ToString() ?? etag);

            EnsureSuccess(response);
            await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
            try
            {
                using var document = await JsonDocument.ParseAsync(stream,
                    new JsonDocumentOptions { AllowDuplicateProperties = false }, deadline.Token);
                return new MeterAppReleaseCheck(ParseRelease(document.RootElement), response.Headers.ETag?.ToString());
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException("Malformed MeterApp release metadata.", exception);
            }
        }
        catch (OperationCanceledException exception) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("MeterApp release metadata timed out.", exception);
        }
    }

    public async Task<string> DownloadAsync(MeterAppAsset asset, Stream destination, long maxBytes,
        TimeSpan timeout, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);
        if (asset.Id <= 0 || asset.Size <= 0 || asset.Name is not (ManifestName or ArchiveName))
            throw new InvalidDataException("Invalid MeterApp asset metadata.");
        if (asset.Size > maxBytes)
            throw new InvalidDataException("MeterApp asset exceeds the configured download byte limit.");

        using var deadline = CreateDeadline(timeout, cancellationToken);
        try
        {
            using var response = await GetAssetAsync(asset.Id, deadline.Token);
            EnsureSuccess(response);
            if (response.Content.Headers.ContentLength > maxBytes)
                throw new InvalidDataException("MeterApp asset exceeds the configured download byte limit.");

            await using var input = await response.Content.ReadAsStreamAsync(deadline.Token);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[64 * 1024];
            long total = 0;
            int count;
            while ((count = await input.ReadAsync(buffer, deadline.Token)) > 0)
            {
                if (count > maxBytes - total)
                    throw new InvalidDataException("MeterApp asset exceeds the configured download byte limit.");
                total += count;
                hash.AppendData(buffer.AsSpan(0, count));
                await destination.WriteAsync(buffer.AsMemory(0, count), deadline.Token);
            }

            var digest = Convert.ToHexStringLower(hash.GetHashAndReset());
            if (total != asset.Size || asset.Sha256 is not null && !digest.Equals(asset.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("MeterApp asset size or SHA-256 digest differs from release metadata.");

            return digest;
        }
        catch (OperationCanceledException exception) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("MeterApp asset download timed out.", exception);
        }
    }

    private async Task<HttpResponseMessage> GetAssetAsync(long id, CancellationToken cancellationToken)
    {
        using var request = CreateApiRequest(new Uri(repositoryApi, $"assets/{id.ToString(CultureInfo.InvariantCulture)}"),
            "application/octet-stream");
        var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        for (var redirects = 0; IsRedirect(response.StatusCode); redirects++)
        {
            var location = response.Headers.Location;
            response.Dispose();
            if (redirects >= 5 || location is null || !IsAllowedAssetLocation(location))
                throw new InvalidDataException("Unexpected GitHub asset redirect destination.");

            // Signed release-asset URLs are bearer URLs. Do not send the GitHub token to them.
            using var redirected = new HttpRequestMessage(HttpMethod.Get, location);
            response = await http.SendAsync(redirected, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        return response;
    }

    private HttpRequestMessage CreateApiRequest(Uri uri, string accept)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.UserAgent.ParseAdd("CarTrack/0.1.0");
        request.Headers.Accept.ParseAdd(accept);
        request.Headers.Add("X-GitHub-Api-Version", "2026-03-10");
        if (!string.IsNullOrWhiteSpace(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private void EnsureSuccess(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.OK)
            return;

        var exhausted = response.Headers.TryGetValues("X-RateLimit-Remaining", out var remaining) && remaining.Contains("0");
        if (response.StatusCode == HttpStatusCode.TooManyRequests || response.StatusCode == HttpStatusCode.Forbidden &&
            (response.Headers.RetryAfter is not null || exhausted))
        {
            var retryAt = response.Headers.RetryAfter?.Date;
            if (response.Headers.RetryAfter?.Delta is { } delay)
                retryAt = timeProvider.GetUtcNow() + delay;
            if (exhausted && response.Headers.TryGetValues("X-RateLimit-Reset", out var reset) &&
                long.TryParse(reset.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) &&
                seconds >= 0 && seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds())
            {
                var rateLimitReset = DateTimeOffset.FromUnixTimeSeconds(seconds);
                if (retryAt is null || retryAt < rateLimitReset)
                    retryAt = rateLimitReset;
            }
            throw new MeterAppRateLimitException(retryAt);
        }

        throw new HttpRequestException($"GitHub returned HTTP {(int)response.StatusCode}.", null, response.StatusCode);
    }

    private static MeterAppRelease ParseRelease(JsonElement root)
    {
        try
        {
            var id = root.GetProperty("id").GetInt64();
            var tag = root.GetProperty("tag_name").GetString();
            if (id <= 0 || string.IsNullOrEmpty(tag) || !tag.StartsWith('v') ||
                !Version.TryParse(tag[1..], out var version) || version.Build < 0 || version.Revision >= 0 ||
                tag[1..] != version.ToString(3) ||
                root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean())
                throw new InvalidDataException("Expected a stable MeterApp release.");

            var assets = root.GetProperty("assets").EnumerateArray().ToArray();
            var manifest = ParseAsset(assets, ManifestName);
            var archive = ParseAsset(assets, ArchiveName);
            return new MeterAppRelease(id, tag, manifest, archive);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException("Malformed MeterApp release metadata.", exception);
        }
    }

    private static MeterAppAsset ParseAsset(JsonElement[] assets, string name)
    {
        var asset = assets.Single(item => item.GetProperty("name").GetString() == name);
        var id = asset.GetProperty("id").GetInt64();
        var size = asset.GetProperty("size").GetInt64();
        if (id <= 0 || size <= 0 || asset.GetProperty("state").GetString() != "uploaded")
            throw new InvalidDataException("Incomplete MeterApp release asset.");

        var digest = asset.TryGetProperty("digest", out var value) ? value.GetString() : null;
        if (digest is not null && (!digest.StartsWith("sha256:", StringComparison.Ordinal) || digest.Length != 71 ||
            !digest[7..].All(Uri.IsHexDigit)))
            throw new InvalidDataException("Unsupported MeterApp release asset digest.");

        return new MeterAppAsset(id, name, size, digest?[7..].ToLowerInvariant());
    }

    private static CancellationTokenSource CreateDeadline(TimeSpan timeout, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        return deadline;
    }

    private static bool IsRedirect(HttpStatusCode code) => code is HttpStatusCode.Found or HttpStatusCode.MovedPermanently or
        HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;

    private static bool IsAllowedAssetLocation(Uri uri) => uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps &&
        uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo) &&
        uri.Host is "release-assets.githubusercontent.com" or "objects.githubusercontent.com" or "github-releases.githubusercontent.com";

    public void Dispose() => http.Dispose();
}
