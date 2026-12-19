using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using CarTrack.VehicleCatalog.Providers.MeterApp;

namespace CarTrack.IntegrationTests;

internal sealed record ArchivePause(TaskCompletionSource Entered, TaskCompletionSource Continue);

internal sealed class FixtureGitHub : HttpMessageHandler
{
    private byte[] manifest = [];
    private byte[] archive = [];
    private MeterAppRelease? release;
    private string etag = string.Empty;
    private ArchivePause? pause;
    public bool FailNextArchive { get; set; }
    public TimeSpan? RateLimitNextCheck { get; set; }
    public int ArchiveDownloads { get; private set; }
    public int MetadataRequests { get; private set; }
    public int NotModifiedResponses { get; private set; }

    public void SetRelease(long id, string version, string modelName, long? assetBase = null)
    {
        (manifest, archive) = MeterAppFixtureData.CreateImportFixture(version, modelName);
        var firstAssetId = assetBase ?? id * 10;
        release = new MeterAppRelease(id, $"v{version}", CreateAsset(firstAssetId, MeterAppRelease.ManifestName, manifest),
            CreateAsset(firstAssetId + 1, MeterAppRelease.ArchiveName, archive));
        etag = $"\"{id}-{firstAssetId}\"";
    }

    public ArchivePause PauseNextArchive()
    {
        pause = new ArchivePause(new(TaskCreationOptions.RunContinuationsAsynchronously), new(TaskCreationOptions.RunContinuationsAsynchronously));
        return pause;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var current = release ?? throw new InvalidOperationException("Configure the fixture release before starting an import.");
        var path = request.RequestUri!.AbsolutePath;
        if (path.EndsWith("/releases/latest", StringComparison.Ordinal))
        {
            MetadataRequests++;
            if (RateLimitNextCheck is { } retry)
            {
                RateLimitNextCheck = null;
                var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                limited.Headers.RetryAfter = new RetryConditionHeaderValue(retry);
                return limited;
            }
            if (request.Headers.IfNoneMatch.Any(header => header.ToString() == etag))
            {
                NotModifiedResponses++;
                return new HttpResponseMessage(HttpStatusCode.NotModified);
            }
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    id = current.Id, tag_name = current.Tag, draft = false, prerelease = false,
                    assets = new[] { current.Manifest, current.Archive }.Select(asset => new
                    {
                        id = asset.Id, name = asset.Name, size = asset.Size, state = "uploaded", digest = $"sha256:{asset.Sha256}",
                    }),
                }),
            };
            response.Headers.ETag = new EntityTagHeaderValue(etag);
            return response;
        }
        if (path.EndsWith($"/assets/{current.Manifest.Id}", StringComparison.Ordinal))
            return AssetResponse(manifest);
        if (!path.EndsWith($"/assets/{current.Archive.Id}", StringComparison.Ordinal))
            throw new InvalidOperationException("Unexpected fixture asset request.");

        ArchiveDownloads++;
        if (pause is { } currentPause)
        {
            pause = null;
            currentPause.Entered.TrySetResult();
            await currentPause.Continue.Task.WaitAsync(cancellationToken);
        }
        if (FailNextArchive)
        {
            FailNextArchive = false;
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        }
        return AssetResponse(archive);
    }

    private static MeterAppAsset CreateAsset(long id, string name, byte[] contents) => new(id, name, contents.Length,
        Convert.ToHexStringLower(SHA256.HashData(contents)));

    private static HttpResponseMessage AssetResponse(byte[] contents) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(contents) };
}
