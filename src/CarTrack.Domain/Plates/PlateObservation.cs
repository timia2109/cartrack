using CarTrack.Domain.History;

namespace CarTrack.Domain.Plates;

// The vehicle and observed date belong to the referenced driving event, not to an inferred validity interval.
public sealed class PlateObservation : IRecyclableHistoryEntry
{
    private PlateObservation() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid DrivingEventId { get; private set; }
    public Guid LicensePlateId { get; private set; }
    public Guid Version { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public Guid? DeletionOperationId { get; private set; }

    public static PlateObservation Create(Guid userId, Guid drivingEventId, Guid licensePlateId, DateTimeOffset now)
    {
        if (userId == Guid.Empty || drivingEventId == Guid.Empty || licensePlateId == Guid.Empty)
            throw new ArgumentException("A plate observation requires an owner, driving event and license plate.");
        var observation = new PlateObservation
        {
            Id = Guid.CreateVersion7(), UserId = userId, DrivingEventId = drivingEventId, LicensePlateId = licensePlateId, CreatedAt = now.ToUniversalTime(),
        };
        observation.Touch(now);
        return observation;
    }

    public void ChangePlate(Guid licensePlateId, DateTimeOffset now)
    {
        EnsureActive();
        if (licensePlateId == Guid.Empty)
            throw new ArgumentException("A license plate is required.", nameof(licensePlateId));
        LicensePlateId = licensePlateId;
        Touch(now);
    }

    public void Delete(Guid operationId, DateTimeOffset now)
    {
        EnsureActive();
        if (operationId == Guid.Empty)
            throw new ArgumentException("A deletion operation ID is required.", nameof(operationId));
        Touch(now);
        DeletedAt = UpdatedAt;
        DeletionOperationId = operationId;
    }

    public void Restore(DateTimeOffset now)
    {
        if (DeletedAt is null)
            throw new InvalidOperationException("The observation is in the recycle bin.");
        DeletedAt = null;
        DeletionOperationId = null;
        Touch(now);
    }

    private void EnsureActive()
    {
        if (DeletedAt is not null)
            throw new InvalidOperationException("The observation is in the recycle bin.");
    }

    private void Touch(DateTimeOffset now)
    {
        var timestamp = now.ToUniversalTime();
        UpdatedAt = timestamp < UpdatedAt ? UpdatedAt : timestamp;
        Version = Guid.CreateVersion7();
    }
}
