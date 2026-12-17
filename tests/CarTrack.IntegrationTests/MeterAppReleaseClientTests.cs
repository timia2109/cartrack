using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using CarTrack.VehicleCatalog.Providers.MeterApp;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class MeterAppReleaseClientTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly byte[] AssetBytes = "fictional asset data"u8.ToArray();
    private static readonly string Digest = Convert.ToHexStringLower(SHA256.HashData(AssetBytes));
    private static readonly MeterAppAsset Asset = new(7, "vehicle-db.csv.tar.gz", AssetBytes.Length, Digest);

    [Fact]
    public async Task LatestReleaseUsesConditionalRequestAndAssetIdentifiers()
    {
        using var client = CreateClient((request, _) =>
        {
            Assert.Equal("https://api.github.com/repos/MeterApp/vehicle-db/releases/latest", request.RequestUri!.AbsoluteUri);
            Assert.Equal("\"previous\"", Assert.Single(request.Headers.IfNoneMatch).ToString());
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            var response = ReleaseResponse();
            response.Headers.ETag = new EntityTagHeaderValue("\"next\"");
            return Task.FromResult(response);
        });
        var result = await client.CheckLatestAsync("\"previous\"", Timeout, CancellationToken);

        Assert.Equal("\"next\"", result.ETag);
        Assert.Equal(42, result.Release!.Id);
        Assert.Equal("v1.2.3", result.Release.Tag);
        Assert.Equal(6, result.Release.Manifest.Id);
        Assert.Equal(Asset, result.Release.Archive);
    }

    [Fact]
    public async Task NotModifiedPreservesTheSentETagAndDoesNotInventARelease()
    {
        using var client = CreateClient((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotModified)));
        var result = await client.CheckLatestAsync("\"previous\"", Timeout, CancellationToken);
        Assert.Null(result.Release);
        Assert.Equal("\"previous\"", result.ETag);
    }

    [Theory]
    [InlineData("prerelease")]
    [InlineData("draft")]
    [InlineData("missing_asset")]
    [InlineData("duplicate_asset")]
    [InlineData("bad_digest")]
    public async Task RejectsIncompatibleReleaseMetadata(string corruption)
    {
        using var client = CreateClient((_, _) => Task.FromResult(ReleaseResponse(corruption)));
        await Assert.ThrowsAsync<InvalidDataException>(() => client.CheckLatestAsync(null, Timeout, CancellationToken));
    }

    [Fact]
    public async Task AssetRedirectUsesOnlyTrustedHostAndDoesNotForwardAuthorization()
    {
        var calls = 0;
        using var client = CreateClient((request, _) =>
        {
            if (++calls == 1)
            {
                Assert.Equal("https://api.github.com/repos/MeterApp/vehicle-db/releases/assets/7", request.RequestUri!.AbsoluteUri);
                Assert.Equal("application/octet-stream", Assert.Single(request.Headers.Accept).MediaType);
                Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
                return Task.FromResult(Redirect("https://release-assets.githubusercontent.com/fictional"));
            }
            Assert.Equal("release-assets.githubusercontent.com", request.RequestUri!.Host);
            Assert.Null(request.Headers.Authorization);
            return Task.FromResult(AssetResponse(AssetBytes));
        });
        using var destination = new MemoryStream();
        Assert.Equal(Digest, await client.DownloadAsync(Asset, destination, AssetBytes.Length, Timeout, CancellationToken));
        Assert.Equal(AssetBytes, destination.ToArray());
        Assert.Equal(2, calls);
    }

    [Theory]
    [InlineData("https://example.invalid/asset")]
    [InlineData("http://release-assets.githubusercontent.com/asset")]
    [InlineData("https://release-assets.githubusercontent.com:8443/asset")]
    public async Task RejectsUntrustedAssetRedirectWithoutFollowingIt(string location)
    {
        var calls = 0;
        using var client = CreateClient((_, _) =>
        {
            calls++;
            return Task.FromResult(Redirect(location));
        });
        using var destination = new MemoryStream();
        await Assert.ThrowsAsync<InvalidDataException>(() => client.DownloadAsync(Asset, destination, 1000, Timeout, CancellationToken));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task CountsActualBytesWithoutContentLengthAndRejectsAnExtraByte()
    {
        using var client = CreateClient((_, _) => Task.FromResult(AssetResponse(AssetBytes.Concat(new byte[] { 1 }).ToArray())));
        using var destination = new MemoryStream();
        var exception = await Assert.ThrowsAsync<InvalidDataException>(() =>
            client.DownloadAsync(Asset, destination, AssetBytes.Length, Timeout, CancellationToken));
        Assert.Contains("byte limit", exception.Message);
    }

    [Theory]
    [InlineData("wrong_digest")]
    [InlineData("wrong_size")]
    public async Task RejectsAnAssetThatDiffersFromReleaseMetadata(string corruption)
    {
        using var client = CreateClient((_, _) => Task.FromResult(AssetResponse(AssetBytes)));
        var metadata = corruption == "wrong_digest" ? Asset with { Sha256 = new string('0', 64) } : Asset with { Size = Asset.Size + 1 };
        using var destination = new MemoryStream();
        await Assert.ThrowsAsync<InvalidDataException>(() => client.DownloadAsync(metadata, destination, 1000, Timeout, CancellationToken));
    }

    [Fact]
    public async Task ReportsPrimaryAndSecondaryRateLimitRetryTimes()
    {
        var now = new DateTimeOffset(2026, 12, 17, 0, 0, 0, TimeSpan.Zero);
        using var primary = CreateClient((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Forbidden);
            response.Headers.Add("X-RateLimit-Remaining", "0");
            response.Headers.Add("X-RateLimit-Reset", now.AddMinutes(2).ToUnixTimeSeconds().ToString());
            return Task.FromResult(response);
        }, new FixedTimeProvider(now));
        var limit = await Assert.ThrowsAsync<MeterAppRateLimitException>(() => primary.CheckLatestAsync(null, Timeout, CancellationToken));
        Assert.Equal(now.AddMinutes(2), limit.RetryAt);

        using var secondary = CreateClient((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(1));
            return Task.FromResult(response);
        }, new FixedTimeProvider(now));
        limit = await Assert.ThrowsAsync<MeterAppRateLimitException>(() => secondary.CheckLatestAsync(null, Timeout, CancellationToken));
        Assert.Equal(now.AddMinutes(1), limit.RetryAt);
    }

    [Fact]
    public async Task MetadataAndDownloadTimeoutsAreIndependentAndCancellationIsPreserved()
    {
        using var client = CreateClient(async (_, cancellationToken) =>
        {
            await Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException();
        });
        using var destination = new MemoryStream();
        var shortTimeout = TimeSpan.FromMilliseconds(50);
        await Assert.ThrowsAsync<TimeoutException>(() => client.CheckLatestAsync(null, shortTimeout, CancellationToken));
        await Assert.ThrowsAsync<TimeoutException>(() => client.DownloadAsync(Asset, destination, 1000, shortTimeout, CancellationToken));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.CheckLatestAsync(null, Timeout, cancelled.Token));
    }

    private static MeterAppReleaseClient CreateClient(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send,
        TimeProvider? timeProvider = null) => new(new HttpClient(new TestHandler(send)) { Timeout = System.Threading.Timeout.InfiniteTimeSpan },
            "MeterApp/vehicle-db", "fictional-token", timeProvider ?? TimeProvider.System);

    private static HttpResponseMessage ReleaseResponse(string? corruption = null)
    {
        var assets = new List<object>
        {
            new { name = "datapackage.json", id = 6, size = 10, state = "uploaded", digest = (string?)null },
            new { name = Asset.Name, id = Asset.Id, size = Asset.Size, state = "uploaded", digest = corruption == "bad_digest" ? "md5:invalid" : $"sha256:{Digest}" },
        };
        if (corruption == "missing_asset") assets.RemoveAt(1);
        if (corruption == "duplicate_asset") assets.Add(assets[1]);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { id = 42, tag_name = "v1.2.3", draft = corruption == "draft", prerelease = corruption == "prerelease", assets }),
        };
    }

    private static HttpResponseMessage AssetResponse(byte[] bytes) => new(HttpStatusCode.OK)
    {
        Content = new StreamContent(new NonSeekableStream(bytes)),
    };

    private static HttpResponseMessage Redirect(string location) => new(HttpStatusCode.Found)
    {
        Headers = { Location = new Uri(location) },
    };

    private sealed class NonSeekableStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }

    private sealed class TestHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
