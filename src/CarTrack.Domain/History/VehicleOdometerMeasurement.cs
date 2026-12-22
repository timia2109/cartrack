namespace CarTrack.Domain.History;

// Vehicle measurements are distinct from a person's takeover, return and driving-distance records.
public sealed class VehicleOdometerMeasurement
{
    private VehicleOdometerMeasurement() { }

    public Guid Id { get; private set; }
    public Guid PhysicalVehicleId { get; private set; }
    public Guid RecordedByUserId { get; private set; }
    public Guid RequestId { get; private set; }
    public decimal Kilometers { get; private set; }
    public DateTimeOffset MeasuredAt { get; private set; }

    public static VehicleOdometerMeasurement Create(Guid physicalVehicleId, Guid userId, Guid requestId, decimal kilometers, DateTimeOffset measuredAt)
    {
        if (physicalVehicleId == Guid.Empty || userId == Guid.Empty || requestId == Guid.Empty)
            throw new ArgumentException("A vehicle, recorder and request ID are required.");
        ArgumentOutOfRangeException.ThrowIfNegative(kilometers);
        return new VehicleOdometerMeasurement
        {
            Id = Guid.CreateVersion7(), PhysicalVehicleId = physicalVehicleId, RecordedByUserId = userId,
            RequestId = requestId, Kilometers = kilometers, MeasuredAt = NormalizeTime(measuredAt),
        };
    }

    public static DateTimeOffset NormalizeTime(DateTimeOffset timestamp) =>
        new(timestamp.UtcTicks - timestamp.UtcTicks % 10, TimeSpan.Zero);

    public VehicleOdometerMeasurement CopyTo(Guid physicalVehicleId) =>
        Create(physicalVehicleId, RecordedByUserId, RequestId, Kilometers, MeasuredAt);
}
