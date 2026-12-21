namespace CarTrack.Domain.Vehicles;

// Stable shared identity; personal vehicle records retain ownership, history and private metadata.
public sealed class PhysicalVehicle
{
    private PhysicalVehicle() { }

    public Guid Id { get; private set; }

    internal static PhysicalVehicle Create(Guid id) => new() { Id = id };
}
