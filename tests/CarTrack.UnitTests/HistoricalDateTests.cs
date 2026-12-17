using CarTrack.Domain.History;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class HistoricalDateTests
{
    [Fact]
    public void PreservesYearMonthAndDayPrecisionAndLeapDay()
    {
        var year = new HistoricalDate(2024);
        Assert.Equal(HistoricalDatePrecision.Year, year.Precision);
        Assert.Null(year.Month);
        Assert.Null(year.Day);
        Assert.Equal(new DateOnly(2024, 1, 1), year.Earliest);
        Assert.Equal(new DateOnly(2024, 12, 31), year.Latest);

        var month = new HistoricalDate(2024, 2);
        Assert.Equal(HistoricalDatePrecision.Month, month.Precision);
        Assert.Equal(2, month.Month);
        Assert.Null(month.Day);
        Assert.Equal(new DateOnly(2024, 2, 1), month.Earliest);
        Assert.Equal(new DateOnly(2024, 2, 29), month.Latest);
        Assert.Equal(new DateOnly(2023, 2, 28), new HistoricalDate(2023, 2).Latest);

        var day = new HistoricalDate(2024, 2, 29);
        Assert.Equal(HistoricalDatePrecision.Day, day.Precision);
        Assert.Equal(new DateOnly(2024, 2, 29), day.Earliest);
        Assert.Equal(day.Earliest, day.Latest);
        Assert.Equal(day, new HistoricalDate(2024, 2, 29));
        Assert.NotEqual(day, month);
    }

    [Theory]
    [InlineData(0, null, null)]
    [InlineData(10000, null, null)]
    [InlineData(2024, 0, null)]
    [InlineData(2024, 13, null)]
    [InlineData(2023, 2, 29)]
    [InlineData(2024, 4, 31)]
    [InlineData(2024, null, 10)]
    public void RejectsInvalidCalendarComponents(int year, int? month, int? day) =>
        Assert.ThrowsAny<ArgumentException>(() => new HistoricalDate(year, month, day));

    [Fact]
    public void ExactIntervalsAreInclusiveAndDisjointOnTheFollowingDay()
    {
        var january = new ConfirmedDateInterval(new(2024, 1, 1), new(2024, 1, 31));
        AssertOverlap(DateIntervalOverlap.Definite, january, new(new(2024, 1, 31), new(2024, 2, 10)));
        AssertOverlap(DateIntervalOverlap.None, january, new(new(2024, 2, 1), new(2024, 2, 10)));
    }

    [Fact]
    public void ImpreciseDatesCanProduceDefinitePossibleAndNoOverlap()
    {
        var winter = new ConfirmedDateInterval(new(2024, 1), new(2024, 3));
        AssertOverlap(DateIntervalOverlap.Definite, winter, Day(2024, 2, 15));
        AssertOverlap(DateIntervalOverlap.Possible, winter, Day(2024, 1, 1));
        AssertOverlap(DateIntervalOverlap.None, winter, Day(2024, 4, 1));
        AssertOverlap(DateIntervalOverlap.Possible, new(new(2024), new(2024)), Day(2024, 7, 1));
    }

    [Fact]
    public void SameMonthUnknownBoundariesDoNotImplyFullMonthCoverage()
    {
        var unknownDayInterval = new ConfirmedDateInterval(new(2024, 5), new(2024, 5));
        AssertOverlap(DateIntervalOverlap.Possible, unknownDayInterval, Day(2024, 5, 15));
        AssertOverlap(DateIntervalOverlap.None, unknownDayInterval, Day(2024, 6, 1));
        AssertOverlap(DateIntervalOverlap.Definite, unknownDayInterval, new(new(2024, 5, 1), new(2024, 5, 31)));
    }

    [Fact]
    public void ExcludesInadmissibleRefinementsWhereTheStartWouldFollowTheEnd()
    {
        AssertOverlap(DateIntervalOverlap.Definite, new(new(2024, 5), new(2024, 5, 1)), Day(2024, 5, 1));
        AssertOverlap(DateIntervalOverlap.Definite, new(new(2024, 5, 31), new(2024, 5)), Day(2024, 5, 31));
        AssertOverlap(DateIntervalOverlap.None, new(new(2024, 5), new(2024, 5, 1)), Day(2024, 5, 2));
        Assert.Throws<ArgumentException>(() => new ConfirmedDateInterval(new(2024, 6), new(2024, 5)));
    }

    [Fact]
    public void ExplicitlyOpenIntervalsUseThePrecisionOfTheirStart()
    {
        var open = new ConfirmedDateInterval(new(2024, 6), null);
        AssertOverlap(DateIntervalOverlap.None, open, Day(2024, 5, 31));
        AssertOverlap(DateIntervalOverlap.Possible, open, Day(2024, 6, 1));
        AssertOverlap(DateIntervalOverlap.Definite, open, Day(2024, 7, 1));
        AssertOverlap(DateIntervalOverlap.Definite, open, new(new(2025), null));
    }

    [Fact]
    public void ConfirmedIntervalsEndAfterTheLastDayOfTheSuppliedPrecision()
    {
        var start = new HistoricalDate(2023);
        var day = new ConfirmedDateInterval(start, new HistoricalDate(2024, 2, 15));
        Assert.False(day.HasEndedOn(new DateOnly(2024, 2, 15)));
        Assert.True(day.HasEndedOn(new DateOnly(2024, 2, 16)));

        var month = new ConfirmedDateInterval(start, new HistoricalDate(2024, 2));
        Assert.False(month.HasEndedOn(new DateOnly(2024, 2, 29)));
        Assert.True(month.HasEndedOn(new DateOnly(2024, 3, 1)));

        var year = new ConfirmedDateInterval(start, new HistoricalDate(2024));
        Assert.False(year.HasEndedOn(new DateOnly(2024, 12, 31)));
        Assert.True(year.HasEndedOn(new DateOnly(2025, 1, 1)));
        Assert.False(new ConfirmedDateInterval(start, null).HasEndedOn(DateOnly.MaxValue));
    }

    private static ConfirmedDateInterval Day(int year, int month, int day) => new(new(year, month, day), new(year, month, day));

    private static void AssertOverlap(DateIntervalOverlap expected, ConfirmedDateInterval first, ConfirmedDateInterval second)
    {
        Assert.Equal(expected, first.OverlapWith(second));
        Assert.Equal(expected, second.OverlapWith(first));
    }
}
