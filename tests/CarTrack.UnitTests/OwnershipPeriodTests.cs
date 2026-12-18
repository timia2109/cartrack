using CarTrack.Domain.History;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class OwnershipPeriodTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Owner = Guid.CreateVersion7();
    private static readonly Guid Vehicle = Guid.CreateVersion7();

    [Fact]
    public void PlannedImpreciseEndRemainsCurrentThroughItsLastPossibleDay()
    {
        var period = OwnershipPeriod.Create(Owner, Vehicle, new OwnershipProfile { Until = new HistoricalDate(2028, 6), Type = OwnershipType.Leasing }, Now);
        Assert.Null(period.From);
        Assert.True(period.IsCurrentOn(new DateOnly(2028, 6, 30)));
        Assert.False(period.IsCurrentOn(new DateOnly(2028, 7, 1)));
        Assert.Equal(new HistoricalDate(2028, 6), period.Until);
    }

    [Fact]
    public void EndedOwnershipWithoutEndDateIsNotAnOpenConfirmedInterval()
    {
        var ended = OwnershipPeriod.Create(Owner, Vehicle, new OwnershipProfile { From = new HistoricalDate(2020), Status = OwnershipStatus.Ended }, Now);
        Assert.False(ended.IsCurrentOn(new DateOnly(2026, 12, 18)));
        Assert.Null(ended.GetKnownInterval());
        Assert.Null(ended.Until);
    }

    [Fact]
    public void TransitionRequiresThePreciselyConfirmedStartingDay()
    {
        var prior = Guid.CreateVersion7();
        var day = new DateOnly(2026, 12, 18);
        var transition = new OwnershipTransition(prior, day);
        Assert.Throws<ArgumentException>(() => OwnershipPeriod.Create(Owner, Vehicle,
            new OwnershipProfile { From = new HistoricalDate(2026, 12) }, Now, transition));
        var period = OwnershipPeriod.Create(Owner, Vehicle, new OwnershipProfile { From = new HistoricalDate(2026, 12, 18) }, Now, transition);
        Assert.Equal(prior, period.TransitionFromPeriodId);
        Assert.Equal(day, period.TransitionOn);
    }

    [Fact]
    public void OwnershipMileageUsesOnlyTheRelevantRecordedEndpoint()
    {
        var period = OwnershipPeriod.Create(Owner, Vehicle, new OwnershipProfile { From = new HistoricalDate(2020) }, Now);
        OdometerReading Reading(decimal km, OdometerReadingKind kind, HistoricalDate? date) =>
            OdometerReading.Create(Owner, period.Id, new OdometerReadingProfile(km, kind, date), Now);
        var takeover = Reading(35000, OdometerReadingKind.Takeover, new HistoricalDate(2020));
        var first = Reading(52300, OdometerReadingKind.Intermediate, new HistoricalDate(2023));
        var latest = Reading(82500, OdometerReadingKind.Intermediate, new HistoricalDate(2025));
        var returned = Reading(120000, OdometerReadingKind.Return, new HistoricalDate(2026));
        var today = new DateOnly(2026, 12, 18);
        Assert.Equal(47500m, OwnershipMileage.Calculate(period, [takeover, first, latest, returned], today).Kilometers);
        var undated = Reading(90000, OdometerReadingKind.Intermediate, null);
        Assert.Null(OwnershipMileage.Calculate(period, [takeover, latest, undated], today).Kilometers);
        period.Change(period.GetProfile() with { Status = OwnershipStatus.Ended }, Now);
        Assert.Equal(85000m, OwnershipMileage.Calculate(period, [takeover, first, latest, returned], today).Kilometers);
        Assert.Null(OwnershipMileage.Calculate(period, [takeover, latest], today).Kilometers);
    }
}
