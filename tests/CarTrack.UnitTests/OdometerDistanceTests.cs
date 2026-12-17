using CarTrack.Domain.History;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class OdometerDistanceTests
{
    [Fact]
    public void UsesTheDifferenceBetweenTheTwoKnownReadings()
    {
        Assert.Equal(new OdometerDistance(123m, false), OdometerDistance.FromReadings(1000m, 1123m));
        Assert.Equal(new OdometerDistance(0m, false), OdometerDistance.FromReadings(1000m, 1000m));
        Assert.Equal(new OdometerDistance(1.5m, false), OdometerDistance.FromReadings(0m, 1.5m));
    }

    [Fact]
    public void MissingReadingsRemainUnknownAndReversedReadingsRequireAWarning()
    {
        Assert.Equal(new OdometerDistance(null, false), OdometerDistance.FromReadings(null, 100m));
        Assert.Equal(new OdometerDistance(null, false), OdometerDistance.FromReadings(100m, null));
        Assert.Equal(new OdometerDistance(null, false), OdometerDistance.FromReadings(null, null));
        Assert.Equal(new OdometerDistance(null, true), OdometerDistance.FromReadings(1000m, 999m));
    }

    [Fact]
    public void RejectsNegativeReadingsEvenIfTheOtherReadingIsUnknown()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => OdometerDistance.FromReadings(-1m, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => OdometerDistance.FromReadings(null, -1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => OdometerDistance.FromReadings(-1m, 100m));
    }
}
