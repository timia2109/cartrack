namespace CarTrack.Domain.History;

public static class OwnershipMileage
{
    public static OdometerDistance Calculate(OwnershipPeriod period, IEnumerable<OdometerReading> readings, DateOnly today)
    {
        var active = readings.Where(reading => reading.DeletedAt is null && reading.OwnershipPeriodId == period.Id).ToArray();
        var takeover = active.SingleOrDefault(reading => reading.Kind == OdometerReadingKind.Takeover);
        var endpoint = period.IsCurrentOn(today)
            ? FindLatestIntermediate(active.Where(reading => reading.Kind == OdometerReadingKind.Intermediate).ToArray())
            : active.SingleOrDefault(reading => reading.Kind == OdometerReadingKind.Return);
        return OdometerDistance.FromReadings(takeover?.Kilometers, endpoint?.Kilometers);
    }

    private static OdometerReading? FindLatestIntermediate(OdometerReading[] readings)
    {
        if (readings.Length == 1)
            return readings[0];
        // Multiple uncertain or undated readings do not establish which reading was last.
        return readings.SingleOrDefault(candidate => candidate.Date is { } date && readings.All(other => other.Id == candidate.Id ||
            other.Date is { } otherDate && otherDate.Latest < date.Earliest));
    }
}
