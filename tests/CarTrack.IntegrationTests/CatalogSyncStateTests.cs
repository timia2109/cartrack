using CarTrack.Application.Catalog;
using CarTrack.Domain.Catalog;
using CarTrack.Infrastructure.Persistence;
using CarTrack.VehicleCatalog.Providers.MeterApp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class CatalogSyncStateTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private const string Provider = "fictional-provider";
    private static readonly string ManifestHash = new('a', 64);
    private static readonly string ArchiveHash = new('b', 64);
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task FailedNewReleaseRemainsPendingAfterRestartAndUnchangedMetadata()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        var first = CreateRelease(1, "v1.0.0", 10, 11);
        var second = CreateRelease(2, "v2.0.0", 12, 13);
        Assert.Equal(second, MeterAppRelease.FromMetadata(second.ToMetadata()));
        Guid stateId;

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<ICatalogSyncStateStore>();
            await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
            Assert.True(await lease.TryAcquireAsync(CancellationToken));
            Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
            var state = await store.GetOrCreateForImportAsync(Provider, CancellationToken);
            stateId = state.Id;
            Assert.Same(state, await store.GetOrCreateForImportAsync(Provider, CancellationToken));
            Assert.Null(state.LastSeen);
            Assert.Null(state.LastApplied);
            state.Observe(first.ToMetadata(), "\"etag-one\"", Start);
            state.MarkApplied(first.ToMetadata(), ManifestHash, ArchiveHash, 1, Start.AddSeconds(1));
            state.MarkSuccessfulCheck(Start.AddSeconds(1), Start.AddDays(1));
            var run = new CatalogSyncRun(Provider, CatalogSyncTrigger.Scheduled, Start);
            run.ObserveRelease(first.ToMetadata());
            run.MarkApplied(new CatalogSyncSummary(16, 0, 0, 0, 0, 1), Start.AddSeconds(1));
            store.AddRun(run);
            await store.SaveAsync(CancellationToken);
        }

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<ICatalogSyncStateStore>();
            await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
            Assert.True(await lease.TryAcquireAsync(CancellationToken));
            Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
            var state = await store.GetOrCreateForImportAsync(Provider, CancellationToken);
            Assert.Equal(stateId, state.Id);
            Assert.False(state.RequiresImport);
            var now = Start.AddDays(1);
            state.Observe(second.ToMetadata(), "\"etag-two\"", now);
            state.SetSchedule(now.AddMinutes(15), 1);
            var run = new CatalogSyncRun(Provider, CatalogSyncTrigger.Scheduled, now);
            run.ObserveRelease(second.ToMetadata());
            run.MarkFailed(CatalogSyncFailureCategory.Network, now.AddSeconds(1));
            store.AddRun(run);
            await store.SaveAsync(CancellationToken);
        }

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<ICatalogSyncStateStore>();
            await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
            Assert.True(await lease.TryAcquireAsync(CancellationToken));
            Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
            var state = await store.GetOrCreateForImportAsync(Provider, CancellationToken);
            Assert.Equal(stateId, state.Id);
            Assert.Equal(first.ToMetadata(), state.LastApplied);
            Assert.Equal(second.ToMetadata(), state.LastSeen);
            Assert.Equal(1, state.ConsecutiveFailures);
            Assert.True(state.RequiresImport);
            var now = Start.AddDays(1).AddMinutes(15);
            state.Observe(null, "\"etag-two\"", now);
            Assert.True(state.RequiresImport);
            Assert.Equal(second, MeterAppRelease.FromMetadata(state.LastSeen!));
            state.MarkApplied(second.ToMetadata(), ManifestHash, ArchiveHash, 2, now.AddSeconds(1));
            state.MarkSuccessfulCheck(now.AddSeconds(1), now.AddDays(1));
            var run = new CatalogSyncRun(Provider, CatalogSyncTrigger.Scheduled, now);
            run.ObserveRelease(second.ToMetadata());
            run.MarkApplied(new CatalogSyncSummary(2, 1, 0, 0, 16, 2), now.AddSeconds(1));
            store.AddRun(run);
            await store.SaveAsync(CancellationToken);
        }

        await using var readScope = host.Services.CreateAsyncScope();
        var reader = readScope.ServiceProvider.GetRequiredService<ICatalogSyncStateStore>();
        var final = await reader.ReadAsync(Provider, CancellationToken);
        Assert.NotNull(final);
        Assert.Equal(second.ToMetadata(), final.LastSeen);
        Assert.Equal(second.ToMetadata(), final.LastApplied);
        Assert.Equal(ManifestHash, final.AppliedManifestDigest);
        Assert.Equal(ArchiveHash, final.AppliedArchiveDigest);
        Assert.Equal(2L, final.AppliedMissingEvidenceSources);
        Assert.Equal(0, final.ConsecutiveFailures);
        Assert.False(final.RequiresImport);
        Assert.Equal(7, final.Id.Version);
        var history = await reader.GetRunsAsync(Provider, 0, 10, CancellationToken);
        Assert.Equal(3, history.Total);
        Assert.Equal(new[] { CatalogSyncRunStatus.Applied, CatalogSyncRunStatus.Failed, CatalogSyncRunStatus.Applied }, history.Runs.Select(run => run.Status));
        Assert.Equal(1L, history.Runs[0].Updated);
        Assert.Equal(CatalogSyncFailureCategory.Network, history.Runs[1].FailureCategory);
        Assert.Equal(7, history.Runs[0].Id.Version);
    }

    [Fact]
    public async Task InterruptedRunsAreClosedOnlyAfterReacquiringTheImportLeaseAndHistoryIsPagedStably()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        Guid runningId;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<ICatalogSyncStateStore>();
            await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
            Assert.True(await lease.TryAcquireAsync(CancellationToken));
            Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
            await store.GetOrCreateForImportAsync(Provider, CancellationToken);
            var run = new CatalogSyncRun(Provider, CatalogSyncTrigger.Manual, Start);
            runningId = run.Id;
            store.AddRun(run);
            var cancelled = new CatalogSyncRun(Provider, CatalogSyncTrigger.Manual, Start);
            cancelled.MarkCancelled(Start);
            store.AddRun(cancelled);
            await store.SaveAsync(CancellationToken);
        }

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<ICatalogSyncStateStore>();
            await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.MarkInterruptedRunsAsync(Provider, Start.AddMinutes(1), CancellationToken));
            Assert.True(await lease.TryAcquireAsync(CancellationToken));
            Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
            await store.MarkInterruptedRunsAsync(Provider, Start.AddMinutes(1), CancellationToken);
            await store.SaveAsync(CancellationToken);
        }

        await using var readScope = host.Services.CreateAsyncScope();
        var reader = readScope.ServiceProvider.GetRequiredService<ICatalogSyncStateStore>();
        var all = await reader.GetRunsAsync(Provider, 0, 10, CancellationToken);
        Assert.Equal(2, all.Total);
        var firstPage = await reader.GetRunsAsync(Provider, 0, 1, CancellationToken);
        var secondPage = await reader.GetRunsAsync(Provider, 1, 1, CancellationToken);
        Assert.Equal(all.Runs[0].Id, Assert.Single(firstPage.Runs).Id);
        Assert.Equal(all.Runs[1].Id, Assert.Single(secondPage.Runs).Id);
        Assert.Equal(CatalogSyncRunStatus.Interrupted, all.Runs.Single(run => run.Id == runningId).Status);
        Assert.Equal(Start.AddMinutes(1), all.Runs.Single(run => run.Id == runningId).CompletedAt);
        Assert.Equal(0, Assert.IsType<CatalogProviderState>(await reader.ReadAsync(Provider, CancellationToken)).ConsecutiveFailures);
    }

    [Fact]
    public void StateRejectsUnprovenUnchangedResponsesAndMismatchedAppliedDigests()
    {
        var state = new CatalogProviderState(Provider);
        Assert.Throws<InvalidDataException>(() => state.Observe(null, "\"etag\"", Start));
        var release = CreateRelease(1, "v1.0.0", 10, 11).ToMetadata();
        state.Observe(release, "\"etag\"", Start);
        Assert.Throws<InvalidOperationException>(() => state.MarkSuccessfulCheck(Start, Start.AddDays(1)));
        Assert.Throws<InvalidDataException>(() => state.MarkApplied(release, new string('c', 64), ArchiveHash, 0, Start));
        Assert.Null(state.LastApplied);
        Assert.True(state.RequiresImport);
    }

    private static MeterAppRelease CreateRelease(long id, string tag, long manifestId, long archiveId) => new(id, tag,
        new MeterAppAsset(manifestId, MeterAppRelease.ManifestName, 100, ManifestHash),
        new MeterAppAsset(archiveId, MeterAppRelease.ArchiveName, 1000, ArchiveHash));
}
