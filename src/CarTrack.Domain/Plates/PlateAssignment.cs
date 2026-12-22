using CarTrack.Domain.History;

namespace CarTrack.Domain.Plates;

public sealed record PlateAssignmentProfile
{
    public required HistoricalDate ValidFrom { get; init; }
    public HistoricalDate? ValidUntil { get; init; }
    public bool IsPrimary { get; init; }
}

public sealed record PlateTransition(Guid PreviousAssignmentId, DateOnly Day);

public sealed class PlateAssignment : IRecyclableHistoryEntry
{
    private PlateAssignment() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid VehicleId { get; private set; }
    public Guid LicensePlateId { get; private set; }
    public Guid SharedAssignmentId { get; private set; }
    public Guid Version { get; private set; }
    public int ValidFromYear { get; private set; }
    public int? ValidFromMonth { get; private set; }
    public int? ValidFromDay { get; private set; }
    public int? ValidUntilYear { get; private set; }
    public int? ValidUntilMonth { get; private set; }
    public int? ValidUntilDay { get; private set; }
    public HistoricalDate ValidFrom => new(ValidFromYear, ValidFromMonth, ValidFromDay);
    public HistoricalDate? ValidUntil => ValidUntilYear is { } year ? new HistoricalDate(year, ValidUntilMonth, ValidUntilDay) : null;
    public bool IsPrimary { get; private set; }
    public Guid? TransitionFromAssignmentId { get; private set; }
    public DateOnly? TransitionOn { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public Guid? DeletionOperationId { get; private set; }

    public static PlateAssignment Create(Guid userId, Guid vehicleId, Guid licensePlateId, PlateAssignmentProfile profile,
        DateTimeOffset now, PlateTransition? transition = null)
    {
        if (userId == Guid.Empty || vehicleId == Guid.Empty || licensePlateId == Guid.Empty)
            throw new ArgumentException("A confirmed plate assignment requires an owner, vehicle and license plate.");
        var assignment = new PlateAssignment
        {
            Id = Guid.CreateVersion7(), UserId = userId, VehicleId = vehicleId, LicensePlateId = licensePlateId, CreatedAt = now.ToUniversalTime(),
        };
        assignment.Apply(profile, transition);
        assignment.SharedAssignmentId = assignment.Id;
        assignment.Touch(now);
        return assignment;
    }

    public void Change(PlateAssignmentProfile profile, DateTimeOffset now, PlateTransition? transition = null, Guid? correctedPlateId = null)
    {
        EnsureActive();
        if (correctedPlateId == Guid.Empty)
            throw new ArgumentException("A license plate is required.", nameof(correctedPlateId));
        Apply(profile, transition);
        LicensePlateId = correctedPlateId ?? LicensePlateId;
        Touch(now);
    }

    public void SetPrimary(bool primary, DateTimeOffset now)
    {
        EnsureActive();
        if (IsPrimary == primary)
            return;
        IsPrimary = primary;
        Touch(now);
    }

    public void ClearTransitionReference(DateTimeOffset now)
    {
        if (TransitionFromAssignmentId is null)
            return;
        TransitionFromAssignmentId = null;
        TransitionOn = null;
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

    public void Restore(DateTimeOffset now, PlateAssignmentProfile? correctedProfile = null, PlateTransition? transition = null, Guid? correctedPlateId = null)
    {
        if (DeletedAt is null)
            throw new InvalidOperationException("The assignment is in the recycle bin.");
        if (correctedPlateId == Guid.Empty)
            throw new ArgumentException("A license plate is required.", nameof(correctedPlateId));
        if (correctedProfile is not null)
            Apply(correctedProfile, transition);
        LicensePlateId = correctedPlateId ?? LicensePlateId;
        DeletedAt = null;
        DeletionOperationId = null;
        Touch(now);
    }

    public ConfirmedDateInterval GetInterval() => new(ValidFrom, ValidUntil);
    public bool IsActiveOn(DateOnly date) => ValidFrom.Earliest <= date && (ValidUntil is null || date <= ValidUntil.Latest);

    public PlateAssignmentProfile GetProfile() => new() { ValidFrom = ValidFrom, ValidUntil = ValidUntil, IsPrimary = IsPrimary };

    public PlateAssignment CopyTo(Guid userId, Guid vehicleId, Guid licensePlateId)
    {
        var copy = new PlateAssignment
        {
            Id = Guid.CreateVersion7(), UserId = userId, VehicleId = vehicleId, LicensePlateId = licensePlateId,
            SharedAssignmentId = SharedAssignmentId, CreatedAt = CreatedAt,
        };
        copy.Apply(GetProfile(), null);
        copy.DeletedAt = DeletedAt;
        copy.DeletionOperationId = DeletionOperationId;
        copy.Touch(UpdatedAt);
        return copy;
    }

    public void SynchronizeFrom(PlateAssignment source, Guid plateId, PlateTransition? transition)
    {
        if (GetProfile() == source.GetProfile() && LicensePlateId == plateId && GetTransition() == transition &&
            DeletedAt == source.DeletedAt && DeletionOperationId == source.DeletionOperationId)
            return;
        Apply(source.GetProfile(), transition);
        LicensePlateId = plateId;
        DeletedAt = source.DeletedAt;
        DeletionOperationId = source.DeletionOperationId;
        Touch(source.UpdatedAt);
    }
    public PlateTransition? GetTransition() => TransitionFromAssignmentId is { } previous && TransitionOn is { } day
        ? new PlateTransition(previous, day) : null;

    private void Apply(PlateAssignmentProfile profile, PlateTransition? transition)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _ = new ConfirmedDateInterval(profile.ValidFrom, profile.ValidUntil);
        if (transition is not null && (transition.PreviousAssignmentId == Guid.Empty || transition.PreviousAssignmentId == Id ||
            profile.ValidFrom.Precision != HistoricalDatePrecision.Day || transition.Day != profile.ValidFrom.Earliest))
            throw new ArgumentException("A plate transition requires an explicit starting day and previous assignment.", nameof(transition));
        ValidFromYear = profile.ValidFrom.Year;
        ValidFromMonth = profile.ValidFrom.Month;
        ValidFromDay = profile.ValidFrom.Day;
        ValidUntilYear = profile.ValidUntil?.Year;
        ValidUntilMonth = profile.ValidUntil?.Month;
        ValidUntilDay = profile.ValidUntil?.Day;
        IsPrimary = profile.IsPrimary;
        TransitionFromAssignmentId = transition?.PreviousAssignmentId;
        TransitionOn = transition?.Day;
    }

    private void EnsureActive()
    {
        if (DeletedAt is not null)
            throw new InvalidOperationException("The assignment is in the recycle bin.");
    }

    private void Touch(DateTimeOffset now)
    {
        var timestamp = now.ToUniversalTime();
        UpdatedAt = timestamp < UpdatedAt ? UpdatedAt : timestamp;
        Version = Guid.CreateVersion7();
    }
}
