using CarTrack.Domain.History;

namespace CarTrack.Domain.Statistics;

public sealed record AnnualDistancePart(int Year, decimal Kilometers, bool Estimated);
public sealed record AnnualDistanceAllocation(IReadOnlyList<AnnualDistancePart> Parts, IReadOnlyList<int> UnallocatedYears);
public sealed record DatedOdometerValue(HistoricalDate? Date, decimal Kilometers);

public static class AnnualDistance
{
    public static AnnualDistanceAllocation ForDrivingEvent(DrivingEvent entry)
    {
        if (entry.Date is not { } from)
            return new AnnualDistanceAllocation([], []);
        var until = entry.EndDate ?? from;
        var years = Years(from.Earliest.Year, until.Latest.Year);
        if (entry.Distance.Kilometers is not { } kilometers)
            return new AnnualDistanceAllocation([], years);
        if (years.Length == 1)
            return new AnnualDistanceAllocation([new AnnualDistancePart(years[0], kilometers, false)], []);
        if (from.Precision != HistoricalDatePrecision.Day || until.Precision != HistoricalDatePrecision.Day)
            return new AnnualDistanceAllocation([], years);
        // A driving event includes both its first and last calendar day.
        return new AnnualDistanceAllocation(Allocate(from.Earliest.DayNumber, until.Earliest.DayNumber + 1m, kilometers, estimated: true), []);
    }

    public static AnnualDistanceAllocation ForOdometerReadings(IEnumerable<DatedOdometerValue> values)
    {
        var dated = values.Where(value => value.Date is not null).OrderBy(value => value.Date!.Earliest).ThenBy(value => value.Date!.Latest).ToArray();
        var clusters = new List<List<DatedOdometerValue>>();
        DateOnly? latest = null;
        foreach (var value in dated)
        {
            var date = value.Date!;
            if (latest is null || date.Earliest > latest.Value)
            {
                clusters.Add([value]);
                latest = date.Latest;
            }
            else
            {
                clusters[^1].Add(value);
                if (date.Latest > latest.Value)
                    latest = date.Latest;
            }
        }
        var unallocated = new HashSet<int>();
        var parts = new List<AnnualDistancePart>();
        foreach (var cluster in clusters.Where(cluster => cluster.Count > 1))
            unallocated.UnionWith(Years(cluster.Min(value => value.Date!.Earliest.Year), cluster.Max(value => value.Date!.Latest.Year)));
        for (var index = 1; index < clusters.Count; index++)
        {
            var previous = clusters[index - 1];
            var next = clusters[index];
            var start = previous[0];
            var end = next[0];
            if (previous.Count != 1 || next.Count != 1 || end.Kilometers < start.Kilometers)
            {
                var firstPossible = previous.Min(value => value.Date!.Earliest);
                var lastPossible = next.Max(value => value.Date!.Latest);
                var lastCovered = lastPossible > firstPossible ? lastPossible.AddDays(-1) : firstPossible;
                unallocated.UnionWith(Years(firstPossible.Year, lastCovered.Year));
                continue;
            }
            var from = Midpoint(start.Date!);
            var until = Midpoint(end.Date!);
            var estimated = start.Date!.Precision != HistoricalDatePrecision.Day || end.Date!.Precision != HistoricalDatePrecision.Day ||
                DateOnly.FromDayNumber((int)decimal.Ceiling(until) - 1).Year != start.Date.Earliest.Year;
            parts.AddRange(Allocate(from, until, end.Kilometers - start.Kilometers, estimated));
        }
        return new AnnualDistanceAllocation(parts, unallocated.Order().ToArray());
    }

    public static decimal Midpoint(HistoricalDate date) => (date.Earliest.DayNumber + (decimal)date.Latest.DayNumber) / 2m;

    public static int[] Years(int from, int until) => Enumerable.Range(from, until - from + 1).ToArray();

    private static IReadOnlyList<AnnualDistancePart> Allocate(decimal from, decimal until, decimal kilometers, bool estimated)
    {
        var parts = new List<AnnualDistancePart>();
        var duration = until - from;
        if (duration <= 0m)
            throw new ArgumentOutOfRangeException(nameof(until), "An allocation requires a positive elapsed interval.");
        var startYear = DateOnly.FromDayNumber((int)decimal.Floor(from)).Year;
        var allocated = 0m;
        for (var year = startYear; year <= 9999; year++)
        {
            var yearStart = new DateOnly(year, 1, 1).DayNumber;
            var yearEnd = year == 9999 ? DateOnly.MaxValue.DayNumber + 1m : new DateOnly(year + 1, 1, 1).DayNumber;
            var overlap = Math.Min(until, yearEnd) - Math.Max(from, yearStart);
            if (overlap <= 0m)
                break;
            var last = until <= yearEnd;
            var share = last ? kilometers - allocated : kilometers * (overlap / duration);
            parts.Add(new AnnualDistancePart(year, share, estimated));
            allocated += share;
            if (last)
                break;
        }
        return parts;
    }
}
