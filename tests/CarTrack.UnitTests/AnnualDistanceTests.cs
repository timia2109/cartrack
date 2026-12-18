using CarTrack.Domain.History;
using CarTrack.Domain.Statistics;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class AnnualDistanceTests
{
    [Fact]
    public void TwoYearMeasuredIntervalProducesEqualEstimatedPortionsWithoutExtrapolation()
    {
        var result = AnnualDistance.ForOdometerReadings([
            new(new HistoricalDate(2022, 1, 1), 20000m), new(new HistoricalDate(2024, 1, 1), 50000m),
        ]);
        Assert.Equal([new AnnualDistancePart(2022, 15000m, true), new AnnualDistancePart(2023, 15000m, true)], result.Parts);
        Assert.Empty(result.UnallocatedYears);
    }

    [Fact]
    public void MidpointIsUsedOnlyForUnambiguouslyOrderedPartialDateReadings()
    {
        var month = new HistoricalDate(2022, 6);
        var year = new HistoricalDate(2023);
        Assert.Equal(new DateOnly(2022, 6, 15).DayNumber + 0.5m, AnnualDistance.Midpoint(month));
        Assert.Equal(new DateOnly(2023, 7, 2).DayNumber, AnnualDistance.Midpoint(year));
        var result = AnnualDistance.ForOdometerReadings([new(month, 100m), new(year, 150m)]);
        Assert.Equal(50m, result.Parts.Sum(part => part.Kilometers));
        Assert.All(result.Parts, part => Assert.True(part.Estimated));
        var ambiguous = AnnualDistance.ForOdometerReadings([new(year, 100m), new(year, 150m)]);
        Assert.Empty(ambiguous.Parts);
        Assert.Equal([2023], ambiguous.UnallocatedYears);
    }

    [Fact]
    public void AmbiguousAndReversedIntervalsLeaveGapsWhileIndependentIntervalsRemainUsable()
    {
        var result = AnnualDistance.ForOdometerReadings([
            new(new HistoricalDate(2020, 1, 1), 100m), new(new HistoricalDate(2021), 200m), new(new HistoricalDate(2021, 6), 300m),
            new(new HistoricalDate(2022, 1, 1), 400m), new(new HistoricalDate(2023, 1, 1), 200m),
            new(new HistoricalDate(2023, 12, 31), 250m), new(null, 1000m),
        ]);
        Assert.Equal([new AnnualDistancePart(2023, 50m, false)], result.Parts);
        Assert.Equal([2020, 2021, 2022], result.UnallocatedYears);
    }

    [Fact]
    public void InclusiveDrivingDaysAllocateAcrossYearsAndPreserveUnknownAndZero()
    {
        var owner = Guid.CreateVersion7();
        var vehicle = Guid.CreateVersion7();
        var profile = new DrivingEventProfile { Date = new HistoricalDate(2022, 12, 31), EndDate = new HistoricalDate(2023, 1, 2), ManualDistanceKm = 100m };
        var entry = DrivingEvent.Create(owner, vehicle, profile, DateTimeOffset.UtcNow);
        var split = AnnualDistance.ForDrivingEvent(entry);
        Assert.Equal(100m, split.Parts.Sum(part => part.Kilometers));
        Assert.Equal(100m / 3m, split.Parts[0].Kilometers, 24);
        Assert.All(split.Parts, part => Assert.True(part.Estimated));
        var unknown = DrivingEvent.Create(owner, vehicle, profile with { ManualDistanceKm = null }, DateTimeOffset.UtcNow);
        Assert.Equal([2022, 2023], AnnualDistance.ForDrivingEvent(unknown).UnallocatedYears);
        var zero = DrivingEvent.Create(owner, vehicle, profile with { Date = new HistoricalDate(2022), EndDate = null, ManualDistanceKm = 0m }, DateTimeOffset.UtcNow);
        Assert.Equal([new AnnualDistancePart(2022, 0m, false)], AnnualDistance.ForDrivingEvent(zero).Parts);
        var undated = DrivingEvent.Create(owner, vehicle, profile with { Date = null, EndDate = null }, DateTimeOffset.UtcNow);
        Assert.Empty(AnnualDistance.ForDrivingEvent(undated).Parts);
        var partial = DrivingEvent.Create(owner, vehicle, profile with { Date = new HistoricalDate(2022, 12) }, DateTimeOffset.UtcNow);
        Assert.Equal([2022, 2023], AnnualDistance.ForDrivingEvent(partial).UnallocatedYears);
    }
}
