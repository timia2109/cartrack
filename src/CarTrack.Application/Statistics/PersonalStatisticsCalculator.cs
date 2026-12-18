using CarTrack.Domain.History;
using CarTrack.Domain.Statistics;
using CarTrack.Domain.Vehicles;

namespace CarTrack.Application.Statistics;

public static class PersonalStatisticsCalculator
{
    public static PersonalStatistics Calculate(PersonalStatisticsSnapshot snapshot, StatisticsFilter filter, DateOnly today)
    {
        var ownedIds = snapshot.OwnershipPeriods.Select(period => period.VehicleId).ToHashSet();
        var baseVehicles = snapshot.Vehicles.Where(vehicle => Matches(vehicle, filter, ownedIds)).ToArray();
        var baseIds = baseVehicles.Select(vehicle => vehicle.Id).ToHashSet();
        var hasDateFilter = filter.FromYear.HasValue || filter.UntilYear.HasValue;
        var drives = snapshot.DrivingEvents.Where(entry => baseIds.Contains(entry.VehicleId) &&
            (filter.UsageType is null || entry.UsageType == filter.UsageType) && (!hasDateFilter || DrivingYears(entry).Any(year => InRange(year, filter)))).ToArray();
        var readingsByPeriod = snapshot.Readings.ToLookup(reading => reading.OwnershipPeriodId);
        var periods = snapshot.OwnershipPeriods.Where(period => baseIds.Contains(period.VehicleId) &&
            (!hasDateFilter || OwnershipYears(period, today).Concat(ReadingYears(readingsByPeriod[period.Id])).Any(year => InRange(year, filter)))).ToArray();
        var driveIds = drives.Select(entry => entry.VehicleId).ToHashSet();
        var periodVehicleIds = periods.Select(period => period.VehicleId).ToHashSet();
        var matched = baseVehicles.Where(vehicle => filter.UsageType.HasValue ? driveIds.Contains(vehicle.Id) :
            !hasDateFilter || driveIds.Contains(vehicle.Id) || periodVehicleIds.Contains(vehicle.Id)).ToArray();
        var currentIds = snapshot.OwnershipPeriods.Where(period => period.IsCurrentOn(today)).Select(period => period.VehicleId).ToHashSet();
        var yearData = new Dictionary<int, YearAccumulator>();
        YearAccumulator Annual(int year)
        {
            if (!yearData.TryGetValue(year, out var item))
                yearData.Add(year, item = new YearAccumulator());
            return item;
        }
        var drivingDistances = new List<(Guid VehicleId, decimal Kilometers, bool Estimated)>();
        foreach (var entry in drives)
        {
            var years = DrivingYears(entry);
            foreach (var year in years.Where(year => InRange(year, filter)))
            {
                var annual = Annual(year);
                annual.DrivenVehicles.Add(entry.VehicleId);
                annual.DrivingEvents++;
            }
            var allocation = AnnualDistance.ForDrivingEvent(entry);
            foreach (var part in allocation.Parts.Where(part => InRange(part.Year, filter)))
                Annual(part.Year).AddPersonal(part);
            foreach (var year in allocation.UnallocatedYears.Where(year => InRange(year, filter)))
                Annual(year).UnallocatedDrivingEvents++;
            if (entry.Distance.Kilometers is not { } distance)
                continue;
            if (!hasDateFilter || years.Length > 0 && years.All(year => InRange(year, filter)))
                drivingDistances.Add((entry.VehicleId, distance, false));
            else
            {
                var parts = allocation.Parts.Where(part => InRange(part.Year, filter)).ToArray();
                if (parts.Length > 0)
                    drivingDistances.Add((entry.VehicleId, parts.Sum(part => part.Kilometers), parts.Any(part => part.Estimated)));
            }
        }

        var ownershipDistances = new List<(Guid VehicleId, decimal Kilometers, bool Estimated)>();
        var durations = new List<(Guid VehicleId, int Start, int End)>();
        foreach (var period in periods)
        {
            var years = OwnershipYears(period, today);
            foreach (var year in years.Where(year => InRange(year, filter)))
                Annual(year).OwnedVehicles.Add(period.VehicleId);
            var readings = readingsByPeriod[period.Id].ToArray();
            var allocation = AnnualDistance.ForOdometerReadings(readings.Select(reading => new DatedOdometerValue(reading.Date, reading.Kilometers)));
            var parts = allocation.Parts.Where(part => InRange(part.Year, filter)).ToArray();
            foreach (var part in parts)
                Annual(part.Year).AddOwnership(part);
            var mileage = OwnershipMileage.Calculate(period, readings, today);
            var coveredYears = allocation.Parts.Select(part => part.Year).ToHashSet();
            var missing = allocation.UnallocatedYears.ToHashSet();
            missing.UnionWith(years.Where(year => !coveredYears.Contains(year)));
            if (mileage.Kilometers is { } knownMileage && allocation.Parts.Sum(part => part.Kilometers) != knownMileage)
                missing.UnionWith(years.Concat(ReadingYears(readings)));
            foreach (var year in missing.Where(year => InRange(year, filter)))
                Annual(year).UnallocatedOwnershipPeriods.Add(period.Id);
            if (!hasDateFilter && mileage.Kilometers is { } known)
                ownershipDistances.Add((period.VehicleId, known, false));
            else if (hasDateFilter && parts.Length > 0)
                ownershipDistances.Add((period.VehicleId, parts.Sum(part => part.Kilometers), parts.Any(part => part.Estimated)));
            if (Duration(period, filter, today) is { } duration)
                durations.Add((period.VehicleId, duration.Start, duration.End));
        }
        var totalDays = durations.Count == 0 ? (long?)null : durations.GroupBy(item => item.VehicleId).Sum(group => UnionDays(group.Select(item => (item.Start, item.End))));
        var totals = new StatisticsTotals(matched.Length, driveIds.Count,
            matched.Select(vehicle => vehicle.ManufacturerName).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            matched.Select(vehicle => (vehicle.ManufacturerName.ToUpperInvariant(), vehicle.ModelName.ToUpperInvariant())).Distinct().Count(),
            periodVehicleIds.Count(currentIds.Contains), periodVehicleIds.Count(id => !currentIds.Contains(id)), drives.Length,
            Sum(drivingDistances.Select(item => item.Kilometers)), drivingDistances.Count, drives.Length - drivingDistances.Count,
            drivingDistances.Any(item => item.Estimated), Sum(ownershipDistances.Select(item => item.Kilometers)), ownershipDistances.Count,
            periods.Length - ownershipDistances.Count, ownershipDistances.Any(item => item.Estimated),
            totalDays is { } days ? (decimal)days / durations.Count : null, durations.Count, totalDays);
        var technical = snapshot.TechnicalDetails.ToDictionary(details => details.VehicleId);
        var distributions = new StatisticsDistributions(Distribution(matched.Select(vehicle => vehicle.ManufacturerName)),
            Distribution(matched.Select(vehicle => vehicle.VehicleType)), Distribution(matched.Select(vehicle => technical.GetValueOrDefault(vehicle.Id)?.PowertrainType?.ToString())),
            Distribution(matched.SelectMany(vehicle => technical.GetValueOrDefault(vehicle.Id) is { EnergySources.Count: > 0 } details
                ? details.EnergySources.Select(source => (string?)source.ToString()) : [null])),
            Distribution(matched.Select(vehicle => technical.GetValueOrDefault(vehicle.Id)?.Transmission?.ToString())));
        var vehiclesById = baseVehicles.ToDictionary(vehicle => vehicle.Id);
        StatisticRecord? Record(IEnumerable<(Guid Id, decimal Value)> values, bool minimum = false)
        {
            var ordered = minimum ? values.OrderBy(item => item.Value) : values.OrderByDescending(item => item.Value);
            var candidates = ordered.ThenBy(item => item.Id).Take(1).ToArray();
            if (candidates.Length == 0)
                return null;
            var candidate = candidates[0];
            var vehicle = vehiclesById[candidate.Id];
            return new StatisticRecord(new StatisticsVehicle(vehicle.Id, vehicle.ManufacturerName, vehicle.ModelName, vehicle.Nickname), candidate.Value);
        }
        var records = new StatisticsRecords(
            Record(matched.Where(vehicle => technical.GetValueOrDefault(vehicle.Id)?.PowerKw is not null).Select(vehicle => (vehicle.Id, technical[vehicle.Id].PowerKw!.Value))),
            Record(matched.Where(vehicle => technical.GetValueOrDefault(vehicle.Id)?.TopSpeedKmh is not null).Select(vehicle => (vehicle.Id, technical[vehicle.Id].TopSpeedKmh!.Value))),
            Record(matched.Where(vehicle => vehicle.BuildYear.HasValue).Select(vehicle => (vehicle.Id, (decimal)vehicle.BuildYear!.Value)), true),
            Record(matched.Where(vehicle => vehicle.BuildYear.HasValue).Select(vehicle => (vehicle.Id, (decimal)vehicle.BuildYear!.Value))),
            Record(durations.Select(item => (item.VehicleId, (decimal)(item.End - item.Start + 1)))),
            Record(drivingDistances.GroupBy(item => item.VehicleId).Select(group => (group.Key, group.Sum(item => item.Kilometers)))),
            Record(ownershipDistances.GroupBy(item => item.VehicleId).Select(group => (group.Key, group.Sum(item => item.Kilometers)))),
            Record(drives.GroupBy(entry => entry.VehicleId).Select(group => (group.Key, (decimal)group.Count()))));
        var optionYears = snapshot.DrivingEvents.SelectMany(DrivingYears).Concat(snapshot.OwnershipPeriods.SelectMany(period => OwnershipYears(period, today)))
            .Concat(snapshot.Readings.Where(reading => reading.Date is not null).Select(reading => reading.Date!.Year)).ToArray();
        var options = new StatisticsOptions(snapshot.Vehicles.Select(vehicle => vehicle.ManufacturerName).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray(),
            snapshot.Vehicles.Select(vehicle => vehicle.VehicleType).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray(),
            optionYears.Length == 0 ? null : optionYears.Min(), optionYears.Length == 0 ? null : optionYears.Max());
        return new PersonalStatistics(totals, distributions, records, yearData.OrderBy(pair => pair.Key).Select(pair => pair.Value.Build(pair.Key)).ToArray(), options);
    }

    private static bool Matches(Vehicle vehicle, StatisticsFilter filter, HashSet<Guid> ownedIds) =>
        (filter.Manufacturer is null || string.Equals(vehicle.ManufacturerName, filter.Manufacturer, StringComparison.OrdinalIgnoreCase)) &&
        (filter.VehicleType is null || string.Equals(vehicle.VehicleType, filter.VehicleType, StringComparison.OrdinalIgnoreCase)) &&
        (filter.OwnershipScope == StatisticsOwnershipScope.All || ownedIds.Contains(vehicle.Id) == (filter.OwnershipScope == StatisticsOwnershipScope.Owned));

    private static int[] DrivingYears(DrivingEvent entry) => entry.Date is { } date ? AnnualDistance.Years(date.Earliest.Year, (entry.EndDate ?? date).Latest.Year) : [];

    private static int[] OwnershipYears(OwnershipPeriod period, DateOnly today)
    {
        var start = period.From?.Earliest.Year;
        var end = period.IsCurrentOn(today) ? today.Year : period.Until?.Latest.Year;
        return start is null && end is null ? [] : AnnualDistance.Years(start ?? end!.Value, end ?? start!.Value);
    }

    private static int[] ReadingYears(IEnumerable<OdometerReading> readings)
    {
        var years = readings.Where(reading => reading.Date is not null).Select(reading => reading.Date!.Year).ToArray();
        return years.Length == 0 ? [] : AnnualDistance.Years(years.Min(), years.Max());
    }

    private static bool InRange(int year, StatisticsFilter filter) => (!filter.FromYear.HasValue || year >= filter.FromYear) &&
        (!filter.UntilYear.HasValue || year <= filter.UntilYear);

    private static (int Start, int End)? Duration(OwnershipPeriod period, StatisticsFilter filter, DateOnly today)
    {
        if (period.From is not { Precision: HistoricalDatePrecision.Day } from)
            return null;
        var end = period.IsCurrentOn(today) ? today : period.Until is { Precision: HistoricalDatePrecision.Day } until ? until.Earliest : (DateOnly?)null;
        if (end is null)
            return null;
        var startDay = Math.Max(from.Earliest.DayNumber, filter.FromYear is { } fromYear ? new DateOnly(fromYear, 1, 1).DayNumber : 0);
        var endDay = Math.Min(end.Value.DayNumber, filter.UntilYear is { } untilYear ? new DateOnly(untilYear, 12, 31).DayNumber : DateOnly.MaxValue.DayNumber);
        return endDay >= startDay ? (startDay, endDay) : null;
    }

    private static long UnionDays(IEnumerable<(int Start, int End)> intervals)
    {
        long total = 0;
        var latest = -1;
        foreach (var interval in intervals.OrderBy(interval => interval.Start).ThenBy(interval => interval.End))
        {
            total += Math.Max(0, interval.End - Math.Max(interval.Start, latest + 1) + 1);
            latest = Math.Max(latest, interval.End);
        }
        return total;
    }

    private static decimal? Sum(IEnumerable<decimal> values)
    {
        var items = values.ToArray();
        return items.Length == 0 ? null : items.Sum();
    }

    private static IReadOnlyList<StatisticDistribution> Distribution(IEnumerable<string?> values) => values.GroupBy(value => value, StringComparer.OrdinalIgnoreCase)
        .Select(group => new StatisticDistribution(group.Key, group.Count())).OrderByDescending(item => item.Count).ThenBy(item => item.Value, StringComparer.OrdinalIgnoreCase).ToArray();

    private sealed class YearAccumulator
    {
        public HashSet<Guid> DrivenVehicles { get; } = [];
        public HashSet<Guid> OwnedVehicles { get; } = [];
        public int DrivingEvents { get; set; }
        public int UnallocatedDrivingEvents { get; set; }
        public HashSet<Guid> UnallocatedOwnershipPeriods { get; } = [];
        private decimal? personalDistance;
        private bool personalEstimated;
        private decimal? ownershipMileage;
        private bool ownershipEstimated;

        public void AddPersonal(AnnualDistancePart part)
        {
            personalDistance = (personalDistance ?? 0m) + part.Kilometers;
            personalEstimated |= part.Estimated;
        }

        public void AddOwnership(AnnualDistancePart part)
        {
            ownershipMileage = (ownershipMileage ?? 0m) + part.Kilometers;
            ownershipEstimated |= part.Estimated;
        }

        public StatisticsYear Build(int year) => new(year, DrivenVehicles.Count, OwnedVehicles.Count, DrivingEvents, personalDistance,
            personalEstimated, UnallocatedDrivingEvents, ownershipMileage, ownershipEstimated, UnallocatedOwnershipPeriods.Count);
    }
}
