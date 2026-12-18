using CarTrack.VehicleCatalog;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class CatalogSyncScheduleTests
{
    [Fact]
    public void FirstCheckIsDueImmediatelyAndSuccessfulCheckSurvivesSchedulerRestart()
    {
        var clock = new TestClock();
        var options = new CatalogSyncOptions();
        var schedule = new CatalogSyncSchedule(options, clock);
        Assert.True(schedule.IsAutomaticCheckDue(CatalogSyncScheduleState.Initial));

        // A proven unchanged release is also a successful check.
        var persisted = schedule.AfterSuccess();
        Assert.Equal(clock.GetUtcNow().AddHours(24), persisted.NextCheckAt);
        Assert.Equal(0, persisted.ConsecutiveFailures);

        var restarted = new CatalogSyncSchedule(options, clock);
        clock.Advance(TimeSpan.FromHours(24) - TimeSpan.FromTicks(1));
        Assert.False(restarted.IsAutomaticCheckDue(persisted));
        clock.Advance(TimeSpan.FromTicks(1));
        Assert.True(restarted.IsAutomaticCheckDue(persisted));
    }

    [Fact]
    public void FailureSequenceRetainsBackoffAcrossRestartsAndReturnsToRegularInterval()
    {
        var clock = new TestClock();
        var options = new CatalogSyncOptions();
        var state = CatalogSyncScheduleState.Initial;
        var delays = new[] { TimeSpan.FromMinutes(15), TimeSpan.FromHours(1), TimeSpan.FromHours(6),
            TimeSpan.FromHours(24), TimeSpan.FromHours(24) };

        foreach (var delay in delays)
        {
            var schedule = new CatalogSyncSchedule(options, clock);
            Assert.True(schedule.IsAutomaticCheckDue(state));
            var failureTime = clock.GetUtcNow();
            state = schedule.AfterFailure(state);
            Assert.Equal(failureTime + delay, state.NextCheckAt);

            var restarted = new CatalogSyncSchedule(options, clock);
            clock.Advance(delay - TimeSpan.FromTicks(1));
            Assert.False(restarted.IsAutomaticCheckDue(state));
            clock.Advance(TimeSpan.FromTicks(1));
            Assert.True(restarted.IsAutomaticCheckDue(state));
        }

        var recovered = new CatalogSyncSchedule(options, clock);
        Assert.Equal(5, state.ConsecutiveFailures);
        state = recovered.AfterSuccess();
        Assert.Equal(0, state.ConsecutiveFailures);
        clock.Advance(TimeSpan.FromHours(24));
        Assert.Equal(clock.GetUtcNow().AddMinutes(15), recovered.AfterFailure(state).NextCheckAt);
    }

    [Fact]
    public void RateLimitCannotBeRetriedBeforeEitherTheBackoffOrGitHubRetryTime()
    {
        var clock = new TestClock();
        var schedule = new CatalogSyncSchedule(new CatalogSyncOptions(), clock);
        var now = clock.GetUtcNow();
        Assert.Equal(now.AddHours(2), schedule.AfterFailure(CatalogSyncScheduleState.Initial, now.AddHours(2)).NextCheckAt);
        Assert.Equal(now.AddMinutes(15), schedule.AfterFailure(CatalogSyncScheduleState.Initial, now.AddMinutes(1)).NextCheckAt);
    }

    [Fact]
    public void LockContentionSchedulesShortRetryWithoutIncrementingFailuresOrShorteningExistingBackoff()
    {
        var clock = new TestClock();
        var schedule = new CatalogSyncSchedule(new CatalogSyncOptions(), clock);
        var now = clock.GetUtcNow();
        var retry = schedule.AfterLockContention(new CatalogSyncScheduleState(now, 2));
        Assert.Equal(now.AddSeconds(60), retry.NextCheckAt);
        Assert.Equal(2, retry.ConsecutiveFailures);
        Assert.False(schedule.IsAutomaticCheckDue(retry));
        clock.Advance(TimeSpan.FromSeconds(60));
        Assert.True(schedule.IsAutomaticCheckDue(retry));
        var futureBackoff = new CatalogSyncScheduleState(now.AddHours(1), 2);
        Assert.Equal(futureBackoff, schedule.AfterLockContention(futureBackoff));

        var custom = new CatalogSyncSchedule(new CatalogSyncOptions { LockRetryDelay = TimeSpan.FromSeconds(20) }, clock);
        Assert.Equal(clock.GetUtcNow().AddSeconds(20), custom.AfterLockContention(CatalogSyncScheduleState.Initial).NextCheckAt);
    }

    [Fact]
    public void DisabledAutomaticChecksAreNeverDue()
    {
        var clock = new TestClock();
        var schedule = new CatalogSyncSchedule(new CatalogSyncOptions { Enabled = false }, clock);
        Assert.False(schedule.IsAutomaticCheckDue(CatalogSyncScheduleState.Initial));
        Assert.False(schedule.IsAutomaticCheckDue(new(clock.GetUtcNow().AddDays(-1), 2)));
    }

    [Fact]
    public void IndividualRetryDelaysCanBeOverriddenWithoutReplacingTheRemainingDefaults()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["CatalogSync:Interval"] = "12:00:00",
            ["CatalogSync:RetryDelays:1"] = "02:00:00",
            ["CatalogSync:MaxRetirementPercent"] = "5.5",
            ["CatalogSync:MaxArchiveBytes"] = "10000000",
        }).Build();
        var options = new CatalogSyncOptions();
        configuration.GetSection("CatalogSync").Bind(options);

        Assert.True(options.HasValidRetryDelays());
        Assert.Equal(TimeSpan.FromMinutes(15), options.RetryDelays[0]);
        Assert.Equal(TimeSpan.FromHours(2), options.RetryDelays[1]);
        Assert.Equal(TimeSpan.FromHours(6), options.RetryDelays[2]);
        Assert.Equal(5.5m, options.MaxRetirementPercent);
        Assert.Equal(10_000_000L, options.MaxArchiveBytes);
        Assert.Equal(2_000_000_000L, options.MaxExtractedBytes);

        var clock = new TestClock();
        var schedule = new CatalogSyncSchedule(options, clock);
        Assert.Equal(clock.GetUtcNow().AddHours(2), schedule.AfterFailure(new(null, 1)).NextCheckAt);
        Assert.Equal(clock.GetUtcNow().AddHours(12), schedule.AfterSuccess().NextCheckAt);
    }

    [Fact]
    public void InvalidRetryConfigurationsAndRepositoryPathsAreRecognized()
    {
        var options = new CatalogSyncOptions();
        Assert.True(options.HasValidRetryDelays());
        options.RetryDelays[1] = TimeSpan.Zero;
        Assert.False(options.HasValidRetryDelays());
        options.RetryDelays[1] = TimeSpan.FromHours(1);
        options.RetryDelays[3] = TimeSpan.FromHours(2);
        Assert.False(options.HasValidRetryDelays());

        Assert.True(CatalogSyncOptions.IsValidRepository("MeterApp/vehicle-db"));
        Assert.False(CatalogSyncOptions.IsValidRepository("https://example.invalid/repository"));
        Assert.False(CatalogSyncOptions.IsValidRepository("MeterApp/.."));
        Assert.False(CatalogSyncOptions.IsValidRepository("../vehicle-db"));
        Assert.False(CatalogSyncOptions.IsValidRepository(null));
    }

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset now = new(2026, 12, 17, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan time) => now += time;
    }
}
