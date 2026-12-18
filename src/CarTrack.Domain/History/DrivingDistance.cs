namespace CarTrack.Domain.History;

public sealed class ManualDistanceReplacementRequiredException()
    : InvalidOperationException("Replacing a manual driving distance with odometer readings requires confirmation.");

public sealed record DrivingDistance
{
    private DrivingDistance(decimal? startOdometerKm, decimal? endOdometerKm, decimal? manualDistanceKm)
    {
        StartOdometerKm = startOdometerKm;
        EndOdometerKm = endOdometerKm;
        ManualDistanceKm = manualDistanceKm;
    }

    public decimal? StartOdometerKm { get; }
    public decimal? EndOdometerKm { get; }
    public decimal? ManualDistanceKm { get; }
    public decimal? Kilometers => ReadingDistance.Kilometers ?? ManualDistanceKm;
    public bool HasReversedReadings => ReadingDistance.HasReversedReadings;

    public static DrivingDistance FromInput(decimal? startOdometerKm, decimal? endOdometerKm, decimal? manualDistanceKm,
        DrivingDistance? previous = null, bool confirmManualReplacement = false)
    {
        var readings = OdometerDistance.FromReadings(startOdometerKm, endOdometerKm);
        if (manualDistanceKm is < 0m)
            throw new ArgumentOutOfRangeException(nameof(manualDistanceKm));

        if (readings.Kilometers.HasValue)
        {
            if ((manualDistanceKm.HasValue || previous?.ManualDistanceKm.HasValue == true) && !confirmManualReplacement)
                throw new ManualDistanceReplacementRequiredException();
            // Once replaced, a previous manual value never becomes a hidden fallback.
            manualDistanceKm = null;
        }
        return new DrivingDistance(startOdometerKm, endOdometerKm, manualDistanceKm);
    }

    private OdometerDistance ReadingDistance => OdometerDistance.FromReadings(StartOdometerKm, EndOdometerKm);
}
