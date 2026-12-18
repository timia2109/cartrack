using System.Text.Json.Serialization;
using CarTrack.Domain.History;

namespace CarTrack.Api.History;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record HistoricalDateInput(int Year, int? Month, int? Day)
{
    public HistoricalDate ToHistoricalDate() => new(Year, Month, Day);
    public static HistoricalDateInput? From(HistoricalDate? date) => date is null ? null : new HistoricalDateInput(date.Year, date.Month, date.Day);
}
