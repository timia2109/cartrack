using CarTrack.Application.History;
using CarTrack.Domain.History;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class HistoryCalendarTests
{
    [Theory]
    [InlineData("2024-02-29T22:59:00Z", 2024, 2, 29)]
    [InlineData("2024-02-29T23:00:00Z", 2024, 3, 1)]
    [InlineData("2026-06-30T22:00:00Z", 2026, 7, 1)]
    [InlineData("2026-12-31T23:00:00Z", 2027, 1, 1)]
    public void BerlinCalendarUsesLocalMidnightAndRealCalendarBoundaries(string timestamp, int year, int month, int day)
    {
        var calendar = new HistoryCalendar(new FixedClock(DateTimeOffset.Parse(timestamp)), TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin"));
        Assert.Equal(new DateOnly(year, month, day), calendar.Today);
    }

    [Fact]
    public void UnknownDateComponentsAreOnlyFutureWhenTheirEarliestPossibleDayIsFuture()
    {
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 31, 23, 0, 0, TimeSpan.Zero));
        var berlin = new HistoryCalendar(clock, TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin"));
        var utc = new HistoryCalendar(clock, TimeZoneInfo.Utc);
        Assert.False(berlin.IsDefinitelyFuture(new HistoricalDate(2027)));
        Assert.True(utc.IsDefinitelyFuture(new HistoricalDate(2027)));
        Assert.False(berlin.IsDefinitelyFuture(new HistoricalDate(2027, 1)));
        Assert.True(berlin.IsDefinitelyFuture(new HistoricalDate(2027, 1, 2)));
        Assert.True(berlin.IsDefinitelyFuture(new HistoricalDate(2027, 2)));
        Assert.True(berlin.IsDefinitelyFuture(new HistoricalDate(2028)));
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
