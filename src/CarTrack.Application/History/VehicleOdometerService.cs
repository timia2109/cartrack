using CarTrack.Domain.History;

namespace CarTrack.Application.History;

public sealed record VehicleOdometerDate(int Year, int? Month, int? Day)
{
    public HistoricalDate ToHistoricalDate() => new(Year, Month, Day);
    public static VehicleOdometerDate? From(HistoricalDate? date) => date is null ? null : new(date.Year, date.Month, date.Day);
}

public sealed record VehicleOdometerPoint(Guid Id, decimal Kilometers, DateTimeOffset? MeasuredAt, VehicleOdometerDate? Date, string Kind);
public sealed record VehicleOdometerOverview(decimal? Kilometers, bool Ambiguous, IReadOnlyList<VehicleOdometerPoint> Readings, IReadOnlyList<string> Warnings);
public sealed record VehicleOdometerInput(Guid RequestId, decimal Kilometers, DateTimeOffset? MeasuredAt);

public interface IVehicleOdometerStore
{
    Task<IReadOnlyList<VehicleOdometerPoint>?> ReadAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken);
    Task<VehicleOdometerMeasurement?> FindRequestAsync(Guid physicalVehicleId, Guid userId, Guid requestId, CancellationToken cancellationToken);
    Task AppendAsync(VehicleOdometerMeasurement measurement, CancellationToken cancellationToken);
}

public sealed class VehicleOdometerService(IVehicleOdometerStore store, IVehicleHistoryLock historyLock, HistoryCalendar calendar, TimeProvider timeProvider)
{
    public async Task<VehicleOdometerOverview?> ReadAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken)
    {
        var points = await store.ReadAsync(userId, vehicleId, cancellationToken);
        return points is null ? null : Summarize(points);
    }

    public async Task<VehicleOdometerOverview?> WriteAsync(Guid userId, Guid vehicleId, VehicleOdometerInput input, CancellationToken cancellationToken)
    {
        if (input.RequestId == Guid.Empty || input.Kilometers < 0)
            throw new HistoryValidationException("invalid_odometer_measurement");
        var now = timeProvider.GetUtcNow();
        if (input.MeasuredAt > now)
            throw new HistoryValidationException("future_odometer_date");
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null)
            return null;
        if (transaction.Vehicle.IsHistoricalSnapshot)
            throw new HistoryValidationException("historical_vehicle_readonly");
        var physicalId = transaction.Vehicle.PhysicalVehicleId;
        var existing = await store.FindRequestAsync(physicalId, userId, input.RequestId, cancellationToken);
        if (existing is not null)
        {
            if (existing.Kilometers != input.Kilometers || input.MeasuredAt is { } supplied && existing.MeasuredAt != VehicleOdometerMeasurement.NormalizeTime(supplied))
                throw new HistoryValidationException("odometer_request_conflict");
            return Summarize((await store.ReadAsync(userId, vehicleId, cancellationToken))!);
        }
        var points = (await store.ReadAsync(userId, vehicleId, cancellationToken))!;
        var measurement = VehicleOdometerMeasurement.Create(physicalId, userId, input.RequestId, input.Kilometers, input.MeasuredAt ?? now);
        var appended = new VehicleOdometerPoint(measurement.Id, measurement.Kilometers, measurement.MeasuredAt, null, "Measurement");
        await store.AppendAsync(measurement, cancellationToken);
        var result = Summarize((await store.ReadAsync(userId, vehicleId, cancellationToken))!);
        if (points.Any(other => IsLater(appended, other) && appended.Kilometers < other.Kilometers ||
            IsLater(other, appended) && other.Kilometers < appended.Kilometers))
            result = result with { Warnings = [.. result.Warnings, "reversed_odometer_readings"] };
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    private VehicleOdometerOverview Summarize(IReadOnlyList<VehicleOdometerPoint> readings)
    {
        // Missing dates and overlapping ranges do not establish an ordering. Exact measurements on the same
        // day can be ordered by timestamp; a date-only value cannot be ordered against one of those instants.
        var latest = readings.MaxBy(row => (row.MeasuredAt is { } instant ? calendar.DateOf(instant) : row.Date?.ToHistoricalDate().Earliest,
            row.MeasuredAt));
        var current = latest is not null && readings.All(other => latest.Id == other.Id || IsLater(latest, other))
            ? latest.Kilometers : (decimal?)null;
        var ambiguous = readings.Count > 1 && current is null;
        var ordered = readings.OrderByDescending(row => row.MeasuredAt is { } instant ? calendar.DateOf(instant) : row.Date?.ToHistoricalDate().Latest)
            .ThenByDescending(row => row.MeasuredAt)
            .ThenByDescending(row => row.Id).ToArray();
        return new VehicleOdometerOverview(current, ambiguous, ordered, ambiguous ? ["ambiguous_odometer_order"] : []);
    }

    private bool IsLater(VehicleOdometerPoint candidate, VehicleOdometerPoint other)
    {
        if (candidate.MeasuredAt is { } measured && other.MeasuredAt is { } earlier)
            return measured > earlier;
        var candidateDate = candidate.MeasuredAt is { } instant ? calendar.DateOf(instant) : candidate.Date?.ToHistoricalDate().Earliest;
        var otherDate = other.MeasuredAt is { } timestamp ? calendar.DateOf(timestamp) : other.Date?.ToHistoricalDate().Latest;
        return candidateDate.HasValue && otherDate.HasValue && candidateDate > otherDate;
    }
}
