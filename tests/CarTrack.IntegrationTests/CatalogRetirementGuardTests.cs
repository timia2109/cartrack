using CarTrack.Application.Catalog;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class CatalogRetirementGuardTests
{
    [Fact]
    public void AllowsTheExactLimitAndGroupsWithoutPreviousActiveEntries()
    {
        CatalogRetirementGuard.EnsureAllowed(new(new(100, 10), new(0, 0), new(1000, 100)));
        CatalogRetirementGuard.EnsureAllowed(new(new(0, 0), new(0, 0), new(0, 0)));
    }

    [Theory]
    [InlineData(CatalogRetirementGroup.Manufacturers)]
    [InlineData(CatalogRetirementGroup.Models)]
    [InlineData(CatalogRetirementGroup.ModelYears)]
    public void RejectsTheEntireSnapshotWhenAnyGroupExceedsTheLimit(CatalogRetirementGroup group)
    {
        var allowed = new CatalogRetirementCount(100, 10);
        var missing = new CatalogRetirementCount(100, 11);
        var counts = new CatalogRetirementCounts(
            group == CatalogRetirementGroup.Manufacturers ? missing : allowed,
            group == CatalogRetirementGroup.Models ? missing : allowed,
            group == CatalogRetirementGroup.ModelYears ? missing : allowed);

        var error = Assert.Throws<CatalogRetirementLimitExceededException>(() => CatalogRetirementGuard.EnsureAllowed(counts));
        Assert.Equal(10m, error.LimitPercent);
        Assert.Equal(new CatalogRetirementViolation(group, missing), Assert.Single(error.Violations));
    }

    [Fact]
    public void RecordsAllAffectedGroupsWithThePreviousActiveCounts()
    {
        var error = Assert.Throws<CatalogRetirementLimitExceededException>(() =>
            CatalogRetirementGuard.EnsureAllowed(new(new(200, 21), new(300, 31), new(400, 40))));
        Assert.Equal(new[]
        {
            new CatalogRetirementViolation(CatalogRetirementGroup.Manufacturers, new(200, 21)),
            new CatalogRetirementViolation(CatalogRetirementGroup.Models, new(300, 31)),
        }, error.Violations);
    }

    [Fact]
    public void RespectsConfiguredLimitsWithoutRoundingPercentagesOrOverflowingLongCounts()
    {
        CatalogRetirementGuard.EnsureAllowed(new(new(100, 11), new(100, 12), new(100, 0)), 12m);
        Assert.Throws<CatalogRetirementLimitExceededException>(() =>
            CatalogRetirementGuard.EnsureAllowed(new(new(1000, 121), new(100, 12), new(100, 0)), 12.05m));

        CatalogRetirementGuard.EnsureAllowed(new(new(long.MaxValue, long.MaxValue / 10), new(0, 0), new(0, 0)));
        Assert.Throws<CatalogRetirementLimitExceededException>(() =>
            CatalogRetirementGuard.EnsureAllowed(new(new(long.MaxValue, long.MaxValue / 10 + 1), new(0, 0), new(0, 0))));
    }

    [Fact]
    public void RejectsInvalidCountsAndThresholds()
    {
        var valid = new CatalogRetirementCounts(new(100, 1), new(0, 0), new(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => CatalogRetirementGuard.EnsureAllowed(valid, -1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => CatalogRetirementGuard.EnsureAllowed(valid, 101m));
        Assert.Throws<ArgumentOutOfRangeException>(() => CatalogRetirementGuard.EnsureAllowed(valid with { Manufacturers = new(-1, 0) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => CatalogRetirementGuard.EnsureAllowed(valid with { Models = new(0, 1) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => CatalogRetirementGuard.EnsureAllowed(valid with { ModelYears = new(1, -1) }));
    }
}
