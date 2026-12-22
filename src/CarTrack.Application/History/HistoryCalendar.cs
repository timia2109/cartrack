using CarTrack.Domain.History;

namespace CarTrack.Application.History;

public sealed class HistoryCalendar(TimeProvider timeProvider, TimeZoneInfo timeZone)
{
    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), timeZone).DateTime);
    public DateTimeOffset Now => timeProvider.GetUtcNow();
    public DateOnly DateOf(DateTimeOffset instant) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, timeZone).DateTime);

    public bool IsDefinitelyFuture(HistoricalDate date) => date.Earliest > Today;
}
