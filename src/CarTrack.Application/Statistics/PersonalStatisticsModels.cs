using CarTrack.Domain.History;
using CarTrack.Domain.Vehicles;

namespace CarTrack.Application.Statistics;

public enum StatisticsOwnershipScope { All, Owned, Other }
public sealed record StatisticsFilter(int? FromYear, int? UntilYear, string? Manufacturer, string? VehicleType, DrivingUsageType? UsageType,
    StatisticsOwnershipScope OwnershipScope);
public sealed record PersonalStatisticsSnapshot(IReadOnlyList<Vehicle> Vehicles, IReadOnlyList<DrivingEvent> DrivingEvents,
    IReadOnlyList<OwnershipPeriod> OwnershipPeriods, IReadOnlyList<OdometerReading> Readings, IReadOnlyList<VehicleTechnicalDetails> TechnicalDetails);

public interface IPersonalStatisticsStore
{
    Task<PersonalStatisticsSnapshot> ReadAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed record StatisticsVehicle(Guid Id, string ManufacturerName, string ModelName, string? Nickname);
public sealed record StatisticRecord(StatisticsVehicle Vehicle, decimal Value);
public sealed record StatisticDistribution(string? Value, int Count);
public sealed record StatisticsDistributions(IReadOnlyList<StatisticDistribution> Manufacturers, IReadOnlyList<StatisticDistribution> VehicleTypes,
    IReadOnlyList<StatisticDistribution> Powertrains, IReadOnlyList<StatisticDistribution> EnergySources, IReadOnlyList<StatisticDistribution> Transmissions);
public sealed record StatisticsRecords(StatisticRecord? MostPowerful, StatisticRecord? HighestTopSpeed, StatisticRecord? Oldest,
    StatisticRecord? Newest, StatisticRecord? LongestOwnership, StatisticRecord? HighestPersonalDistance, StatisticRecord? HighestOwnershipMileage,
    StatisticRecord? MostDrivingEvents);
public sealed record StatisticsTotals(int Vehicles, int DrivenVehicles, int Manufacturers, int Models, int CurrentVehicles, int FormerVehicles,
    int DrivingEvents, decimal? PersonalDistanceKm, int KnownDistanceEvents, int UnavailableDistanceEvents, bool PersonalDistanceEstimated,
    decimal? OwnershipMileageKm, int KnownMileagePeriods, int UnavailableMileagePeriods, bool OwnershipMileageEstimated,
    decimal? AverageOwnershipDays, int KnownDurationPeriods, long? TotalOwnershipDays);
public sealed record StatisticsYear(int Year, int DrivenVehicles, int OwnedVehicles, int DrivingEvents, decimal? PersonalDistanceKm,
    bool PersonalDistanceEstimated, int UnallocatedDrivingEvents, decimal? OwnershipMileageKm, bool OwnershipMileageEstimated, int UnallocatedOwnershipPeriods);
public sealed record StatisticsOptions(IReadOnlyList<string> Manufacturers, IReadOnlyList<string> VehicleTypes, int? FirstYear, int? LastYear);
public sealed record PersonalStatistics(StatisticsTotals Totals, StatisticsDistributions Distributions, StatisticsRecords Records,
    IReadOnlyList<StatisticsYear> Years, StatisticsOptions Options);
