namespace CarTrack.Domain.Sharing;

// A historical drive can remain visible in its original physical vehicle chronology while its driver
// retains a separate personal reference. The link never grants access to the driver's private profile.
public sealed class SharedDriveLink
{
    private SharedDriveLink() { }

    public Guid PhysicalVehicleId { get; private set; }
    public Guid DrivingEventId { get; private set; }

    public static SharedDriveLink Create(Guid physicalVehicleId, Guid drivingEventId) => new()
    {
        PhysicalVehicleId = physicalVehicleId, DrivingEventId = drivingEventId,
    };
}
