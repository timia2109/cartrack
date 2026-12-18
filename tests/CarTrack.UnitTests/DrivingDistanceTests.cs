using CarTrack.Domain.History;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class DrivingDistanceTests
{
    [Fact]
    public void ReplacingManualDistanceRequiresConfirmationAndPermanentlyClearsTheFallback()
    {
        var manual = DrivingDistance.FromInput(null, null, 80m);
        Assert.Equal(80m, manual.Kilometers);
        Assert.Throws<ManualDistanceReplacementRequiredException>(() => DrivingDistance.FromInput(100m, 180m, null, manual));
        var calculated = DrivingDistance.FromInput(100m, 180m, 80m, manual, confirmManualReplacement: true);
        Assert.Equal(80m, calculated.Kilometers);
        Assert.Null(calculated.ManualDistanceKm);
        var corrected = DrivingDistance.FromInput(100m, 200m, null, calculated);
        Assert.Equal(100m, corrected.Kilometers);
        var incomplete = DrivingDistance.FromInput(100m, null, null, corrected);
        Assert.Null(incomplete.Kilometers);
        Assert.Null(incomplete.ManualDistanceKm);
    }

    [Fact]
    public void ReversedReadingsCanBeRetainedWithAnIndependentManualDistance()
    {
        var reversed = DrivingDistance.FromInput(150m, 100m, 20m);
        Assert.True(reversed.HasReversedReadings);
        Assert.Equal(150m, reversed.StartOdometerKm);
        Assert.Equal(100m, reversed.EndOdometerKm);
        Assert.Equal(20m, reversed.Kilometers);
        var withoutManual = DrivingDistance.FromInput(150m, 100m, null, reversed);
        Assert.True(withoutManual.HasReversedReadings);
        Assert.Null(withoutManual.Kilometers);
    }

    [Fact]
    public void ZeroIsKnownAndAnyNegativeInputIsInvalid()
    {
        Assert.Equal(0m, DrivingDistance.FromInput(100m, 100m, null).Kilometers);
        Assert.Equal(0m, DrivingDistance.FromInput(null, null, 0m).Kilometers);
        Assert.Throws<ArgumentOutOfRangeException>(() => DrivingDistance.FromInput(-1m, null, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => DrivingDistance.FromInput(null, -1m, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => DrivingDistance.FromInput(null, null, -1m));
    }
}
