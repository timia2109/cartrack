namespace CarTrack.Domain.History;

public enum DateIntervalOverlap
{
    None,
    Possible,
    Definite,
}

// For a confirmed interval only, a missing end represents an explicitly open interval.
public sealed record ConfirmedDateInterval
{
    public ConfirmedDateInterval(HistoricalDate start, HistoricalDate? end)
    {
        ArgumentNullException.ThrowIfNull(start);
        if (end is not null && end.Latest < start.Earliest)
            throw new ArgumentException("The end of the interval is definitely before its start.", nameof(end));

        Start = start;
        End = end;
    }

    public HistoricalDate Start { get; }
    public HistoricalDate? End { get; }

    public bool HasEndedOn(DateOnly date) => End is not null && date > End.Latest;

    public DateIntervalOverlap OverlapWith(ConfirmedDateInterval other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (Start.Earliest > other.LatestEnd || other.Start.Earliest > LatestEnd)
            return DateIntervalOverlap.None;

        // Every admissible pair must overlap. Exclude impossible refinements where an end precedes its start.
        if (LatestFeasibleStart <= other.EarliestFeasibleEnd && other.LatestFeasibleStart <= EarliestFeasibleEnd)
            return DateIntervalOverlap.Definite;

        return DateIntervalOverlap.Possible;
    }

    private DateOnly LatestEnd => End?.Latest ?? DateOnly.MaxValue;

    private DateOnly LatestFeasibleStart => Start.Latest < LatestEnd ? Start.Latest : LatestEnd;

    private DateOnly EarliestFeasibleEnd => End is null ? DateOnly.MaxValue :
        End.Earliest > Start.Earliest ? End.Earliest : Start.Earliest;
}
