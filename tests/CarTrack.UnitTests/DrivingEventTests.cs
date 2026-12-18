using CarTrack.Domain.History;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class DrivingEventTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Owner = Guid.CreateVersion7();
    private static readonly Guid Vehicle = Guid.CreateVersion7();

    [Fact]
    public void UndatedAndMultiDayEventsPreserveExactlyOneEventAndOriginalPrecision()
    {
        var undated = DrivingEvent.Create(Owner, Vehicle, new DrivingEventProfile(), Now);
        Assert.Null(undated.GetDateInterval());
        Assert.Null(undated.Distance.Kilometers);
        var dated = DrivingEvent.Create(Owner, Vehicle, new DrivingEventProfile
        {
            Date = new HistoricalDate(2025, 6), EndDate = new HistoricalDate(2025, 7, 14),
            StartOdometerKm = 100m, EndOdometerKm = 200m, UsageType = DrivingUsageType.RentalCar,
        }, Now);
        Assert.Equal(7, dated.Id.Version);
        Assert.Equal(Vehicle, dated.VehicleId);
        Assert.Equal(Owner, dated.UserId);
        Assert.Equal(new HistoricalDate(2025, 6), dated.Date);
        Assert.Equal(new HistoricalDate(2025, 7, 14), dated.EndDate);
        Assert.Equal(100m, dated.Distance.Kilometers);
        Assert.Equal(DateIntervalOverlap.Definite, dated.GetDateInterval()!.OverlapWith(new ConfirmedDateInterval(new HistoricalDate(2025, 7, 14), new HistoricalDate(2025, 7, 14))));
    }

    [Fact]
    public void EndDateAndOtherDescriptionRequireTheirCorrespondingInputs()
    {
        Assert.Throws<ArgumentException>(() => DrivingEvent.Create(Owner, Vehicle, new DrivingEventProfile { EndDate = new HistoricalDate(2020) }, Now));
        Assert.Throws<ArgumentException>(() => DrivingEvent.Create(Owner, Vehicle, new DrivingEventProfile { Date = new HistoricalDate(2021), EndDate = new HistoricalDate(2020) }, Now));
        Assert.Throws<ArgumentException>(() => DrivingEvent.Create(Owner, Vehicle, new DrivingEventProfile { OtherUsageDescription = "Fiktiv" }, Now));
        var entry = DrivingEvent.Create(Owner, Vehicle, new DrivingEventProfile { UsageType = DrivingUsageType.Other, OtherUsageDescription = "Fiktiv" }, Now);
        Assert.Equal("Fiktiv", entry.OtherUsageDescription);
    }

    [Fact]
    public void EventEditsUseConfirmedDistanceReplacementAndRecycleBinVersions()
    {
        var entry = DrivingEvent.Create(Owner, Vehicle, new DrivingEventProfile { ManualDistanceKm = 60m }, Now);
        var version = entry.Version;
        var updated = entry.GetProfile() with { StartOdometerKm = 100m, EndOdometerKm = 160m };
        Assert.Throws<ManualDistanceReplacementRequiredException>(() => entry.Change(updated, Now));
        Assert.Equal(version, entry.Version);
        entry.Change(updated, Now.AddMinutes(1), confirmManualReplacement: true, overlapConfirmed: true);
        Assert.True(entry.OverlapConfirmed);
        Assert.Null(entry.ManualDistanceKm);
        Assert.Equal(60m, entry.Distance.Kilometers);
        Assert.NotEqual(version, entry.Version);
        var operation = Guid.CreateVersion7();
        entry.Delete(operation, Now.AddDays(1));
        Assert.Equal(operation, entry.DeletionOperationId);
        entry.Restore(Now.AddDays(2));
        Assert.Null(entry.DeletedAt);
        Assert.Null(entry.DeletionOperationId);
        Assert.Equal(60m, entry.Distance.Kilometers);
    }
}
