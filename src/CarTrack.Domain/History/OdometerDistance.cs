namespace CarTrack.Domain.History;

public sealed record OdometerDistance(decimal? Kilometers, bool HasReversedReadings)
{
    public static OdometerDistance FromReadings(decimal? startKilometers, decimal? endKilometers)
    {
        if (startKilometers is < 0m)
            throw new ArgumentOutOfRangeException(nameof(startKilometers));
        if (endKilometers is < 0m)
            throw new ArgumentOutOfRangeException(nameof(endKilometers));

        if (startKilometers is null || endKilometers is null)
            return new OdometerDistance(null, false);

        if (endKilometers < startKilometers)
            return new OdometerDistance(null, true);

        return new OdometerDistance(endKilometers - startKilometers, false);
    }
}
