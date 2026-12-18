using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using CarTrack.Api.Catalog;
using CarTrack.Application.Catalog;
using CarTrack.Domain.Catalog;
using CarTrack.Infrastructure.Persistence;
using CarTrack.VehicleCatalog.Providers.MeterApp;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CarTrack.IntegrationTests;

[Collection("MeterApp temporary files")]
public sealed class CatalogImportJobTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private const string Provider = "meterapp/vehicle-db";

    [Fact]
    public async Task FailedNewReleaseRetriesOnHttp304AndAssetReplacementDoesNotSkipTheImport()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        var upstream = new FixtureGitHub();
        upstream.SetRelease(1, "1.0.0", "Fiktiv A");
        await using var host = CreateHost(connectionString, clock, upstream);
        using var browser = host.CreateClient();

        var first = await RunAsync(host, CatalogSyncTrigger.Scheduled);
        Assert.Equal(CatalogJobOutcome.Applied, first.Outcome);
        Assert.Equal(clock.GetUtcNow().AddDays(1), first.NextCheckAt);
        Assert.Equal(1, upstream.ArchiveDownloads);
        var original = await ReadModelAsync(host);
        Assert.Equal("Fiktiv A", original.Name);
        var initial = await ReadStateAsync(host);
        Assert.Equal("v1.0.0", initial.LastApplied!.Tag);
        Assert.Equal(1, initial.AppliedMissingEvidenceSources);

        Assert.Equal(CatalogJobOutcome.NotDue, (await RunAsync(host, CatalogSyncTrigger.Scheduled)).Outcome);
        Assert.Equal(1, upstream.MetadataRequests);
        clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(CatalogJobOutcome.Unchanged, (await RunAsync(host, CatalogSyncTrigger.Scheduled)).Outcome);
        Assert.Equal(1, upstream.ArchiveDownloads);

        upstream.SetRelease(2, "2.0.0", "Fiktiv B");
        upstream.FailNextArchive = true;
        var failed = await RunAsync(host, CatalogSyncTrigger.Manual);
        Assert.Equal(CatalogJobOutcome.Failed, failed.Outcome);
        var pending = await ReadStateAsync(host);
        Assert.Equal("v2.0.0", pending.LastSeen!.Tag);
        Assert.Equal("v1.0.0", pending.LastApplied!.Tag);
        Assert.Equal(1, pending.ConsecutiveFailures);
        Assert.Equal(clock.GetUtcNow().AddMinutes(15), pending.NextCheckAt);
        Assert.Equal("Fiktiv A", (await ReadModelAsync(host)).Name);

        clock.Advance(TimeSpan.FromMinutes(15));
        Assert.Equal(CatalogJobOutcome.Applied, (await RunAsync(host, CatalogSyncTrigger.Scheduled)).Outcome);
        Assert.Equal(3, upstream.ArchiveDownloads);
        Assert.Equal(2, upstream.NotModifiedResponses);
        var updated = await ReadModelAsync(host);
        Assert.Equal(original.Id, updated.Id);
        Assert.Equal("Fiktiv B", updated.Name);
        Assert.Equal(0, (await ReadStateAsync(host)).ConsecutiveFailures);

        upstream.SetRelease(2, "2.0.0", "Fiktiv C", assetBase: 100);
        Assert.Equal(CatalogJobOutcome.Applied, (await RunAsync(host, CatalogSyncTrigger.Manual)).Outcome);
        Assert.Equal(4, upstream.ArchiveDownloads);
        Assert.Equal("Fiktiv C", (await ReadModelAsync(host)).Name);
        Assert.Equal(original.Id, (await ReadModelAsync(host)).Id);
        var history = await ReadRunsAsync(host);
        Assert.Equal(5, history.Total);
        Assert.Contains(history.Runs, run => run.Status == CatalogSyncRunStatus.Failed && run.FailureCategory == CatalogSyncFailureCategory.Network);
        Assert.Contains(history.Runs, run => run.Status == CatalogSyncRunStatus.Unchanged);
        Assert.Equal(3, history.Runs.Count(run => run.Status == CatalogSyncRunStatus.Applied));
    }

    [Fact]
    public async Task ConcurrentImportIsRejectedAndSchemaLockRemainsAvailableDuringDownload()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        var upstream = new FixtureGitHub();
        upstream.SetRelease(1, "1.0.0", "Fiktiv A");
        var pause = upstream.PauseNextArchive();
        await using var host = CreateHost(connectionString, clock, upstream);
        using var browser = host.CreateClient();
        var first = RunAsync(host, CatalogSyncTrigger.Manual);
        try
        {
            await pause.Entered.Task.WaitAsync(CancellationToken);
            var admission = new List<CatalogJobAdmission>();
            var second = await RunAsync(host, CatalogSyncTrigger.Manual, admission.Add);
            Assert.Equal(CatalogJobOutcome.Busy, second.Outcome);
            Assert.Equal(new[] { CatalogJobAdmission.Busy }, admission);
            Assert.Equal(clock.GetUtcNow().AddSeconds(60), second.NextCheckAt);
            Assert.Equal(1, upstream.ArchiveDownloads);

            await using var other = new NpgsqlConnection(connectionString);
            await other.OpenAsync(CancellationToken);
            Assert.True(await PostgresAdvisoryLock.TryAcquireAsync(other, PostgresAdvisoryLock.Schema, CancellationToken));
            Assert.False(await PostgresAdvisoryLock.TryAcquireAsync(other, PostgresAdvisoryLock.CatalogImport, CancellationToken));
            await PostgresAdvisoryLock.ReleaseAsync(other, PostgresAdvisoryLock.Schema);
        }
        finally
        {
            pause.Continue.TrySetResult();
        }
        Assert.Equal(CatalogJobOutcome.Applied, (await first).Outcome);
        Assert.Equal(1, (await ReadRunsAsync(host)).Total);
    }

    [Fact]
    public async Task CancellationDuringDownloadRetainsPendingReleaseAndRecordsCancelledRunWithoutFailure()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        var upstream = new FixtureGitHub();
        upstream.SetRelease(1, "1.0.0", "Fiktiv A");
        var pause = upstream.PauseNextArchive();
        await using var host = CreateHost(connectionString, clock, upstream);
        using var browser = host.CreateClient();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        var run = RunAsync(host, CatalogSyncTrigger.Manual, cancellationToken: cancel.Token);
        try
        {
            await pause.Entered.Task.WaitAsync(CancellationToken);
            cancel.Cancel();
            Assert.Equal(CatalogJobOutcome.Cancelled, (await run).Outcome);
        }
        finally
        {
            pause.Continue.TrySetResult();
        }
        var state = await ReadStateAsync(host);
        Assert.True(state.RequiresImport);
        Assert.Null(state.LastApplied);
        Assert.Equal(0, state.ConsecutiveFailures);
        Assert.Equal(CatalogSyncRunStatus.Cancelled, Assert.Single((await ReadRunsAsync(host)).Runs).Status);
        Assert.Equal(CatalogJobOutcome.Applied, (await RunAsync(host, CatalogSyncTrigger.Scheduled)).Outcome);
        Assert.Equal(2, upstream.ArchiveDownloads);
    }

    [Fact]
    public async Task SchemaLockAcquiredDuringDownloadDefersTheImportWithoutIncreasingTheFailureCount()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        var upstream = new FixtureGitHub();
        upstream.SetRelease(1, "1.0.0", "Fiktiv A");
        var pause = upstream.PauseNextArchive();
        await using var host = CreateHost(connectionString, clock, upstream);
        using var browser = host.CreateClient();
        var run = RunAsync(host, CatalogSyncTrigger.Manual);
        await using var schemaLocker = new NpgsqlConnection(connectionString);
        await schemaLocker.OpenAsync(CancellationToken);
        try
        {
            await pause.Entered.Task.WaitAsync(CancellationToken);
            Assert.True(await PostgresAdvisoryLock.TryAcquireAsync(schemaLocker, PostgresAdvisoryLock.Schema, CancellationToken));
            pause.Continue.TrySetResult();
            var deferred = await run;
            Assert.Equal(CatalogJobOutcome.Busy, deferred.Outcome);
            Assert.Equal(clock.GetUtcNow().AddSeconds(60), deferred.NextCheckAt);
            var state = await ReadStateAsync(host);
            Assert.Null(state.LastApplied);
            Assert.Equal(0, state.ConsecutiveFailures);
        }
        finally
        {
            pause.Continue.TrySetResult();
            await PostgresAdvisoryLock.ReleaseAsync(schemaLocker, PostgresAdvisoryLock.Schema);
        }

        clock.Advance(TimeSpan.FromSeconds(60));
        Assert.Equal(CatalogJobOutcome.Applied, (await RunAsync(host, CatalogSyncTrigger.Scheduled)).Outcome);
        Assert.Equal(0, (await ReadStateAsync(host)).ConsecutiveFailures);
        var history = await ReadRunsAsync(host);
        Assert.Contains(history.Runs, row => row.Status == CatalogSyncRunStatus.Interrupted);
        Assert.Contains(history.Runs, row => row.Status == CatalogSyncRunStatus.Applied);
    }

    [Fact]
    public async Task RateLimitRetainsTheLastGoodCatalogAndHonorsServerRetryTime()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        var clock = new TestClock();
        var upstream = new FixtureGitHub();
        upstream.SetRelease(1, "1.0.0", "Fiktiv A");
        await using var host = CreateHost(connectionString, clock, upstream);
        using var browser = host.CreateClient();
        Assert.Equal(CatalogJobOutcome.Applied, (await RunAsync(host, CatalogSyncTrigger.Manual)).Outcome);
        var original = await ReadModelAsync(host);
        upstream.RateLimitNextCheck = TimeSpan.FromHours(2);
        var failed = await RunAsync(host, CatalogSyncTrigger.Manual);
        Assert.Equal(CatalogJobOutcome.Failed, failed.Outcome);
        Assert.Equal(clock.GetUtcNow().AddHours(2), failed.NextCheckAt);
        Assert.Equal(original.Id, (await ReadModelAsync(host)).Id);
        Assert.Equal("v1.0.0", (await ReadStateAsync(host)).LastApplied!.Tag);
        Assert.Contains((await ReadRunsAsync(host)).Runs, run => run.FailureCategory == CatalogSyncFailureCategory.RateLimited);
    }

    private static WebApplicationFactory<Program> CreateHost(string connectionString, TestClock clock, FixtureGitHub upstream) =>
        CarTrackTestHost.Create(connectionString).WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.AddSingleton<TimeProvider>(clock);
            services.AddHttpClient("MeterAppGitHub").ConfigurePrimaryHttpMessageHandler(() => upstream);
        }));

    private static async Task<CatalogJobResult> RunAsync(WebApplicationFactory<Program> host, CatalogSyncTrigger trigger,
        Action<CatalogJobAdmission>? admission = null, CancellationToken? cancellationToken = null)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CatalogImportJob>().RunAsync(trigger, admission, cancellationToken ?? CancellationToken);
    }

    private static async Task<CatalogProviderState> ReadStateAsync(WebApplicationFactory<Program> host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return Assert.IsType<CatalogProviderState>(await scope.ServiceProvider.GetRequiredService<ICatalogSyncStateStore>().ReadAsync(Provider, CancellationToken));
    }

    private static async Task<CatalogRunPage> ReadRunsAsync(WebApplicationFactory<Program> host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ICatalogSyncStateStore>().GetRunsAsync(Provider, 0, 20, CancellationToken);
    }

    private static async Task<CatalogModel> ReadModelAsync(WebApplicationFactory<Program> host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CarTrackDbContext>().CatalogModels.AsNoTracking().SingleAsync(CancellationToken);
    }

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset now = new(2026, 12, 18, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan amount) => now += amount;
    }

    private sealed record ArchivePause(TaskCompletionSource Entered, TaskCompletionSource Continue);

    private sealed class FixtureGitHub : HttpMessageHandler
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
            (manifest, archive) = MeterAppArchiveTests.CreateImportFixture(version, modelName);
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
}
