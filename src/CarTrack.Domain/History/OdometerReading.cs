namespace CarTrack.Domain.History;

public enum OdometerReadingKind { Takeover, Intermediate, Return }

public sealed record OdometerReadingProfile(decimal Kilometers, OdometerReadingKind Kind, HistoricalDate? Date);

public sealed class OdometerReading : IRecyclableHistoryEntry
{
    private OdometerReading() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid OwnershipPeriodId { get; private set; }
    public Guid Version { get; private set; }
    public decimal Kilometers { get; private set; }
    public OdometerReadingKind Kind { get; private set; }
    public int? DateYear { get; private set; }
    public int? DateMonth { get; private set; }
    public int? DateDay { get; private set; }
    public HistoricalDate? Date => DateYear is { } year ? new HistoricalDate(year, DateMonth, DateDay) : null;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public Guid? DeletionOperationId { get; private set; }

    public static OdometerReading Create(Guid userId, Guid ownershipPeriodId, OdometerReadingProfile profile, DateTimeOffset now)
    {
        if (userId == Guid.Empty || ownershipPeriodId == Guid.Empty)
            throw new ArgumentException("An odometer reading requires an ownership period and its owner.");
        var reading = new OdometerReading { Id = Guid.CreateVersion7(), UserId = userId, OwnershipPeriodId = ownershipPeriodId, CreatedAt = now.ToUniversalTime() };
        reading.Apply(profile);
        reading.Touch(now);
        return reading;
    }

    public void Change(OdometerReadingProfile profile, DateTimeOffset now)
    {
        EnsureActive();
        Apply(profile);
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

    public void Restore(DateTimeOffset now, OdometerReadingProfile? correction = null)
    {
        if (DeletedAt is null)
            throw new InvalidOperationException("The odometer reading is not in the recycle bin.");
        if (correction is not null)
            Apply(correction);
        DeletedAt = null;
        DeletionOperationId = null;
        Touch(now);
    }

    private void Apply(OdometerReadingProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentOutOfRangeException.ThrowIfNegative(profile.Kilometers);
        if (!Enum.IsDefined(profile.Kind))
            throw new ArgumentOutOfRangeException(nameof(profile));
        Kilometers = profile.Kilometers;
        Kind = profile.Kind;
        DateYear = profile.Date?.Year;
        DateMonth = profile.Date?.Month;
        DateDay = profile.Date?.Day;
    }

    private void EnsureActive()
    {
        if (DeletedAt is not null)
            throw new InvalidOperationException("The odometer reading is in the recycle bin.");
    }

    private void Touch(DateTimeOffset now)
    {
        var timestamp = now.ToUniversalTime();
        UpdatedAt = timestamp < UpdatedAt ? UpdatedAt : timestamp;
        Version = Guid.CreateVersion7();
    }
}
