namespace CarTrack.Infrastructure.Persistence.History;

internal static class HistoricalDateColumns
{
    public static string EarliestDate(string prefix) => $"make_date(\"{prefix}Year\", COALESCE(\"{prefix}Month\", 1), COALESCE(\"{prefix}Day\", 1))";

    public static string LatestDate(string prefix) => $"""
        CASE WHEN "{prefix}Year" IS NULL THEN NULL
            WHEN "{prefix}Month" IS NULL THEN make_date("{prefix}Year", 12, 31)
            WHEN "{prefix}Day" IS NULL THEN (make_date("{prefix}Year", "{prefix}Month", 1) + INTERVAL '1 month - 1 day')::date
            ELSE make_date("{prefix}Year", "{prefix}Month", "{prefix}Day") END
        """;

    public static string ValidComponents(string prefix)
    {
        var year = $"\"{prefix}Year\"";
        var month = $"\"{prefix}Month\"";
        var day = $"\"{prefix}Day\"";
        return $"""
            CASE
                WHEN {year} IS NULL THEN {month} IS NULL AND {day} IS NULL
                WHEN {year} NOT BETWEEN 1 AND 9999 THEN FALSE
                WHEN {month} IS NULL THEN {day} IS NULL
                WHEN {month} NOT BETWEEN 1 AND 12 THEN FALSE
                WHEN {day} IS NULL THEN TRUE
                ELSE {day} BETWEEN 1 AND EXTRACT(DAY FROM (make_date({year}, {month}, 1) + INTERVAL '1 month - 1 day'))
            END
            """;
    }
}
