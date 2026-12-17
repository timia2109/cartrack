namespace CarTrack.Domain.History;

public enum HistoricalDatePrecision
{
    Year,
    Month,
    Day,
}

public sealed record HistoricalDate
{
    public HistoricalDate(int year, int? month = null, int? day = null)
    {
        if (day.HasValue && month is null)
            throw new ArgumentException("A day requires a known month.", nameof(day));

        // Validate the supplied calendar components without storing inferred ones.
        _ = new DateOnly(year, month ?? 1, day ?? 1);
        Year = year;
        Month = month;
        Day = day;
    }

    public int Year { get; }
    public int? Month { get; }
    public int? Day { get; }

    public HistoricalDatePrecision Precision => Day.HasValue ? HistoricalDatePrecision.Day :
        Month.HasValue ? HistoricalDatePrecision.Month : HistoricalDatePrecision.Year;

    public DateOnly Earliest => new(Year, Month ?? 1, Day ?? 1);

    public DateOnly Latest => new(Year, Month ?? 12, Day ??
        (Month is { } month ? DateTime.DaysInMonth(Year, month) : 31));
}
