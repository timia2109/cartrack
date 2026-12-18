using System.Text.Json;
using CarTrack.Application.Catalog;
using CarTrack.Domain.Catalog;
using CarTrack.Infrastructure.Persistence;
using CarTrack.VehicleCatalog;
using CarTrack.VehicleCatalog.Providers.MeterApp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace CarTrack.Api.Catalog;

public enum CatalogJobAdmission { Accepted, Busy, Unavailable }

public enum CatalogJobOutcome { Applied, Unchanged, Failed, Busy, NotDue, Cancelled }

public sealed record CatalogJobResult(CatalogJobOutcome Outcome, DateTimeOffset? NextCheckAt, bool RetryIsLocal = false);

public sealed class CatalogImportJob(CarTrackDbContext db, CatalogImportLease lease, ICatalogSyncStateStore store,
    ICatalogStaging staging, ICatalogDelta delta, MeterAppReleaseClient releaseClient, MeterAppSnapshotLoader loader,
    CatalogSyncSchedule schedule, IOptions<CatalogSyncOptions> syncOptions, TimeProvider timeProvider, ILogger<CatalogImportJob> logger)
{
    private CatalogSyncOptions Options => syncOptions.Value;

    public async Task<CatalogJobResult> RunAsync(CatalogSyncTrigger trigger, Action<CatalogJobAdmission>? onAdmission,
        CancellationToken stoppingToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        deadline.CancelAfter(Options.ImportTimeout);
        var cancellationToken = deadline.Token;
        await using var importLease = lease;
        var provider = Options.ProviderKey;
        var databasePhase = false;
        var notified = false;
        Guid? runId = null;
        Observation? observation = null;

        void Notify(CatalogJobAdmission admission)
        {
            if (notified) return;
            notified = true;
            onAdmission?.Invoke(admission);
        }

        try
        {
            if (!await lease.TryAcquireAsync(cancellationToken))
            {
                Notify(CatalogJobAdmission.Busy);
                return LocalRetry(CatalogJobOutcome.Busy);
            }
            if (!await lease.TryEnterDatabasePhaseAsync(cancellationToken))
            {
                Notify(CatalogJobAdmission.Busy);
                return LocalRetry(CatalogJobOutcome.Busy);
            }
            databasePhase = true;

            var state = await store.GetOrCreateForImportAsync(provider, cancellationToken);
            if (trigger == CatalogSyncTrigger.Scheduled && !schedule.IsAutomaticCheckDue(ScheduleState(state)))
                return new CatalogJobResult(CatalogJobOutcome.NotDue, state.NextCheckAt);

            var now = timeProvider.GetUtcNow();
            var run = new CatalogSyncRun(provider, trigger, now);
            runId = run.Id;
            await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
            {
                await store.MarkInterruptedRunsAsync(provider, now, cancellationToken);
                store.AddRun(run);
                await store.SaveAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            Notify(CatalogJobAdmission.Accepted);
            await lease.ExitDatabasePhaseAsync();
            databasePhase = false;

            var check = await releaseClient.CheckLatestAsync(state.ETag, Options.MetadataTimeout, cancellationToken);
            var observed = check.Release?.ToMetadata();
            var checkedAt = timeProvider.GetUtcNow();
            state.Observe(observed, check.ETag, checkedAt);
            observation = new Observation(observed, check.ETag, checkedAt);
            run.ObserveRelease(state.LastSeen!);

            using var prepared = state.RequiresImport
                ? await loader.PrepareAsync(MeterAppRelease.FromMetadata(state.LastSeen!), cancellationToken)
                : null;

            if (!await lease.TryEnterDatabasePhaseAsync(cancellationToken))
            {
                logger.LogInformation("Catalog database phase deferred because the schema lock is occupied.");
                return await FinalizeUnsuccessfulAsync(runId, false, observation, CatalogJobOutcome.Busy, null);
            }
            databasePhase = true;

            await using var publication = await db.Database.BeginTransactionAsync(cancellationToken);
            CatalogJobOutcome outcome;
            if (prepared is null)
            {
                var completedAt = CompletionTime(run);
                state.MarkSuccessfulCheck(completedAt, schedule.AfterSuccess().NextCheckAt!.Value);
                run.MarkUnchanged(completedAt);
                outcome = CatalogJobOutcome.Unchanged;
            }
            else
            {
                var staged = await staging.StageAsync(prepared.ReadGraph(cancellationToken), cancellationToken);
                var applied = await delta.ApplyAsync(provider, Options.MaxRetirementPercent, cancellationToken);
                var completedAt = CompletionTime(run);
                state.MarkApplied(prepared.Release.ToMetadata(), prepared.ManifestDigest, prepared.ArchiveDigest,
                    staged.MissingEvidenceSources, completedAt);
                state.MarkSuccessfulCheck(completedAt, schedule.AfterSuccess().NextCheckAt!.Value);
                run.MarkApplied(Summarize(applied, staged), completedAt);
                outcome = CatalogJobOutcome.Applied;
            }
            await store.SaveAsync(cancellationToken);
            await publication.CommitAsync(cancellationToken);
            logger.LogInformation("Catalog import finished ({Outcome}, {Release}) in {DurationMilliseconds} ms: {Inserted} inserted, {Updated} updated, {Retired} retired, {Reactivated} reactivated, {Unchanged} unchanged, {MissingEvidenceSources} missing evidence sources.",
                outcome, run.ReleaseTag, (run.CompletedAt!.Value - run.StartedAt).TotalMilliseconds, run.Inserted, run.Updated,
                run.Retired, run.Reactivated, run.Unchanged, run.MissingEvidenceSources);
            return new CatalogJobResult(outcome, state.NextCheckAt);
        }
        catch (Exception exception)
        {
            Notify(CatalogJobAdmission.Unavailable);
            var outcome = stoppingToken.IsCancellationRequested ? CatalogJobOutcome.Cancelled : CatalogJobOutcome.Failed;
            logger.LogWarning("Catalog import ended ({Outcome}, {FailureType}).", outcome, exception.GetType().Name);
            return await FinalizeUnsuccessfulAsync(runId, databasePhase, observation, outcome, exception);
        }
    }

    private async Task<CatalogJobResult> FinalizeUnsuccessfulAsync(Guid? runId, bool databasePhase, Observation? observation,
        CatalogJobOutcome outcome, Exception? exception)
    {
        if (runId is null)
            return LocalRetry(outcome, exception);

        // A failed transaction may have modified tracked objects, and a lost commit response may hide a successful commit.
        // Reload the durable run before recording any outcome, with a bounded cancellation-independent cleanup attempt.
        using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var cancellationToken = cleanup.Token;
        try
        {
            db.ChangeTracker.Clear();
            if (!databasePhase && !await lease.TryEnterDatabasePhaseAsync(cancellationToken))
                return LocalRetry(outcome, exception);
            lease.EnsureDatabasePhase();
            var run = await store.GetRunForImportAsync(runId.Value, cancellationToken);
            if (run is null)
                return LocalRetry(outcome, exception);
            var state = await store.GetOrCreateForImportAsync(run.Provider, cancellationToken);
            if (run.Status is CatalogSyncRunStatus.Applied or CatalogSyncRunStatus.Unchanged)
                return new CatalogJobResult(run.Status == CatalogSyncRunStatus.Applied ? CatalogJobOutcome.Applied : CatalogJobOutcome.Unchanged, state.NextCheckAt);
            if (run.Status != CatalogSyncRunStatus.Running)
                return new CatalogJobResult(outcome, state.NextCheckAt);

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            if (observation is not null)
            {
                state.Observe(observation.Release, observation.ETag, observation.CheckedAt);
                run.ObserveRelease(state.LastSeen!);
            }

            var completedAt = CompletionTime(run);
            if (outcome == CatalogJobOutcome.Cancelled)
            {
                run.MarkCancelled(completedAt);
            }
            else if (outcome == CatalogJobOutcome.Busy)
            {
                ApplySchedule(state, schedule.AfterLockContention(ScheduleState(state)));
                run.MarkSkippedBusy(completedAt);
            }
            else
            {
                ApplySchedule(state, schedule.AfterFailure(ScheduleState(state), (exception as MeterAppRateLimitException)?.RetryAt));
                run.MarkFailed(Classify(exception), completedAt, SafeFailureDetails(exception));
            }
            await store.SaveAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new CatalogJobResult(outcome, state.NextCheckAt);
        }
        catch (Exception recoveryFailure)
        {
            logger.LogWarning("Catalog import outcome could not be persisted ({FailureType}).", recoveryFailure.GetType().Name);
            return LocalRetry(outcome, exception);
        }
    }

    private CatalogJobResult LocalRetry(CatalogJobOutcome outcome, Exception? exception = null) => new(outcome, outcome switch
    {
        CatalogJobOutcome.Cancelled => null,
        CatalogJobOutcome.Failed => schedule.AfterFailure(CatalogSyncScheduleState.Initial, (exception as MeterAppRateLimitException)?.RetryAt).NextCheckAt,
        _ => timeProvider.GetUtcNow() + Options.LockRetryDelay,
    }, RetryIsLocal: true);

    private DateTimeOffset CompletionTime(CatalogSyncRun run)
    {
        var now = timeProvider.GetUtcNow();
        return now < run.StartedAt ? run.StartedAt : now;
    }

    private static CatalogSyncScheduleState ScheduleState(CatalogProviderState state) => new(state.NextCheckAt, state.ConsecutiveFailures);

    private static void ApplySchedule(CatalogProviderState state, CatalogSyncScheduleState next) =>
        state.SetSchedule(next.NextCheckAt!.Value, next.ConsecutiveFailures);

    private static CatalogSyncSummary Summarize(CatalogDeltaResult delta, CatalogStagingResult staging) => new(
        delta.Resources.Values.Sum(row => row.Inserted), delta.Resources.Values.Sum(row => row.Updated),
        delta.Resources.Values.Sum(row => row.Retired), delta.Resources.Values.Sum(row => row.Reactivated),
        delta.Resources.Values.Sum(row => row.Unchanged), staging.MissingEvidenceSources);

    private static CatalogSyncFailureCategory Classify(Exception? exception) => exception switch
    {
        CatalogRetirementLimitExceededException => CatalogSyncFailureCategory.RetirementLimit,
        CatalogIdentityConflictException => CatalogSyncFailureCategory.IdentityConflict,
        MeterAppRateLimitException => CatalogSyncFailureCategory.RateLimited,
        TimeoutException or OperationCanceledException => CatalogSyncFailureCategory.Timeout,
        InvalidDataException => CatalogSyncFailureCategory.InvalidSnapshot,
        HttpRequestException => CatalogSyncFailureCategory.Network,
        NpgsqlException or DbUpdateException => CatalogSyncFailureCategory.Database,
        _ => CatalogSyncFailureCategory.Unexpected,
    };

    private static string? SafeFailureDetails(Exception? exception) => exception switch
    {
        CatalogRetirementLimitExceededException retirement => JsonSerializer.Serialize(new
        {
            limitPercent = retirement.LimitPercent,
            groups = retirement.Violations.Select(violation => new
            {
                group = violation.Group.ToString(), previouslyActive = violation.Count.PreviouslyActive, missing = violation.Count.Missing,
            }),
        }),
        CatalogIdentityConflictException identity => JsonSerializer.Serialize(new { resource = identity.ResourceName }),
        _ => null,
    };

    private sealed record Observation(CatalogReleaseMetadata? Release, string? ETag, DateTimeOffset CheckedAt);
}
