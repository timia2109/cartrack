using CarTrack.Application.Statistics;
using CarTrack.Domain.History;
using CarTrack.Domain.Vehicles;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class PersonalStatisticsTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
    private static readonly StatisticsFilter All = new(null, null, null, null, null, StatisticsOwnershipScope.All);

    [Fact]
    public void SeparatesMileageAndPersonalDistanceAndUsesOneVehiclePerHistory()
    {
        var user = Guid.CreateVersion7();
        var vehicle = Vehicle.Create(user, new VehicleProfile { ManufacturerName = "Example", ModelName = "Fixture", BuildYear = 2020, ModelYear = 2021 }, Now);
        var period = OwnershipPeriod.Create(user, vehicle.Id, new OwnershipProfile { From = new HistoricalDate(2022, 1, 1) }, Now);
        var readings = new[]
        {
            OdometerReading.Create(user, period.Id, new OdometerReadingProfile(20000, OdometerReadingKind.Takeover, new HistoricalDate(2022, 1, 1)), Now),
            OdometerReading.Create(user, period.Id, new OdometerReadingProfile(50000, OdometerReadingKind.Intermediate, new HistoricalDate(2024, 1, 1)), Now),
        };
        var driving = new[]
        {
            DrivingEvent.Create(user, vehicle.Id, new DrivingEventProfile { Date = new HistoricalDate(2022, 12, 31), EndDate = new HistoricalDate(2023, 1, 1), ManualDistanceKm = 100 }, Now),
            DrivingEvent.Create(user, vehicle.Id, new DrivingEventProfile { ManualDistanceKm = 80 }, Now),
        };
        var technical = VehicleTechnicalDetails.Create(user, vehicle.Id, new() { PowertrainType = PowertrainType.PlugInHybrid, EnergySources = [EnergySource.Gasoline, EnergySource.Electricity] });
        var snapshot = new PersonalStatisticsSnapshot([vehicle], driving, [period], readings, [technical]);
        var stats = PersonalStatisticsCalculator.Calculate(snapshot, All, Today);
        Assert.Equal(1, stats.Totals.DrivenVehicles);
        Assert.Equal(2, stats.Totals.DrivingEvents);
        Assert.Equal(180m, stats.Totals.PersonalDistanceKm);
        Assert.False(stats.Totals.PersonalDistanceEstimated);
        Assert.Equal(30000m, stats.Totals.OwnershipMileageKm);
        Assert.False(stats.Totals.OwnershipMileageEstimated);
        Assert.Equal(2020m, stats.Records.Oldest!.Value);
        Assert.Null(stats.Records.MostPowerful);
        Assert.Equal(2, stats.Distributions.EnergySources.Sum(item => item.Count));
        var year = stats.Years.Single(value => value.Year == 2022);
        Assert.Equal(50m, year.PersonalDistanceKm);
        Assert.True(year.PersonalDistanceEstimated);
        Assert.Equal(15000m, year.OwnershipMileageKm);
        Assert.True(year.OwnershipMileageEstimated);
        Assert.Null(stats.Years.Single(value => value.Year == 2024).OwnershipMileageKm);
        Assert.Equal(2, stats.Years.Sum(year => year.DrivingEvents));
        var filtered = PersonalStatisticsCalculator.Calculate(snapshot, All with { FromYear = 2022, UntilYear = 2022 }, Today);
        Assert.Equal(1, filtered.Totals.DrivingEvents);
        Assert.Equal(50m, filtered.Totals.PersonalDistanceKm);
        Assert.True(filtered.Totals.PersonalDistanceEstimated);
        Assert.Equal(15000m, filtered.Totals.OwnershipMileageKm);
        Assert.True(filtered.Totals.OwnershipMileageEstimated);
    }

    [Fact]
    public void OwnershipDurationCountsSharedChangeDayOnceAndExcludesUnknownDuration()
    {
        var user = Guid.CreateVersion7();
        var first = Vehicle.Create(user, new VehicleProfile { ManufacturerName = "Example", ModelName = "Fixture" }, Now);
        var second = Vehicle.Create(user, new VehicleProfile { ManufacturerName = "Example", ModelName = "Second" }, Now);
        var firstPeriod = OwnershipPeriod.Create(user, first.Id, new OwnershipProfile
        {
            Status = OwnershipStatus.Ended, From = new HistoricalDate(2022, 1, 1), Until = new HistoricalDate(2022, 1, 10), Type = OwnershipType.Leasing,
        }, Now);
        var secondPeriod = OwnershipPeriod.Create(user, first.Id, new OwnershipProfile
        {
            Status = OwnershipStatus.Ended, From = new HistoricalDate(2022, 1, 10), Until = new HistoricalDate(2022, 1, 20), Type = OwnershipType.Ownership,
        }, Now, new OwnershipTransition(firstPeriod.Id, new DateOnly(2022, 1, 10)));
        var undated = OwnershipPeriod.Create(user, second.Id, new OwnershipProfile { Status = OwnershipStatus.Ended }, Now);
        var stats = PersonalStatisticsCalculator.Calculate(new([first, second], [], [firstPeriod, secondPeriod, undated], [], []), All, Today);
        Assert.Equal(2, stats.Totals.FormerVehicles);
        Assert.Equal(2, stats.Totals.KnownDurationPeriods);
        Assert.Equal(20L, stats.Totals.TotalOwnershipDays);
        Assert.Equal(10m, stats.Totals.AverageOwnershipDays);
        Assert.Equal(11m, stats.Records.LongestOwnership!.Value);
        Assert.Null(stats.Totals.OwnershipMileageKm);
        Assert.Null(stats.Totals.PersonalDistanceKm);
    }

    [Fact]
    public void UsageFilterOnlyRestrictsDrivingAndDatedReadingsRemainUsableWithUnknownOwnershipDates()
    {
        var user = Guid.CreateVersion7();
        var vehicle = Vehicle.Create(user, new VehicleProfile { ManufacturerName = "Example", ModelName = "Fixture" }, Now);
        var rental = Vehicle.Create(user, new VehicleProfile { ManufacturerName = "Different", ModelName = "Rental" }, Now);
        var period = OwnershipPeriod.Create(user, vehicle.Id, new OwnershipProfile { Status = OwnershipStatus.Ended }, Now);
        var readings = new[]
        {
            OdometerReading.Create(user, period.Id, new OdometerReadingProfile(1000, OdometerReadingKind.Takeover, new HistoricalDate(2022, 1, 1)), Now),
            OdometerReading.Create(user, period.Id, new OdometerReadingProfile(2000, OdometerReadingKind.Return, new HistoricalDate(2023, 1, 1)), Now),
        };
        var drives = new[]
        {
            DrivingEvent.Create(user, vehicle.Id, new DrivingEventProfile { Date = new HistoricalDate(2022), ManualDistanceKm = 100, UsageType = DrivingUsageType.OwnVehicle }, Now),
            DrivingEvent.Create(user, rental.Id, new DrivingEventProfile { Date = new HistoricalDate(2022), ManualDistanceKm = 0, UsageType = DrivingUsageType.RentalCar }, Now),
        };
        var snapshot = new PersonalStatisticsSnapshot([vehicle, rental], drives, [period], readings, []);
        var result = PersonalStatisticsCalculator.Calculate(snapshot, All with { FromYear = 2022, UntilYear = 2022, UsageType = DrivingUsageType.RentalCar }, Today);
        Assert.Equal(1, result.Totals.DrivenVehicles);
        Assert.Equal(0m, result.Totals.PersonalDistanceKm);
        Assert.Equal(1000m, result.Totals.OwnershipMileageKm);
        Assert.False(result.Totals.OwnershipMileageEstimated);
        Assert.Equal(rental.Id, result.Records.MostDrivingEvents!.Vehicle.Id);
        Assert.Equal("Different", result.Distributions.Manufacturers.Single().Value);
        Assert.Null(result.Totals.AverageOwnershipDays);
        var other = PersonalStatisticsCalculator.Calculate(snapshot, All with { OwnershipScope = StatisticsOwnershipScope.Other }, Today);
        Assert.Equal(1, other.Totals.Vehicles);
        Assert.Null(other.Totals.OwnershipMileageKm);
    }
}
