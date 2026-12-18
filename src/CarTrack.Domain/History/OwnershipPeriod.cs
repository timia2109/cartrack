namespace CarTrack.Domain.History;

public enum OwnershipStatus { Current, Ended }

public enum OwnershipType
{
    Ownership, Financing, Leasing, CarSubscription, CompanyCar, LongTermRental, FamilyVehicle, LongTermLoan, Other,
}

public sealed record OwnershipProfile
{
    public HistoricalDate? From { get; init; }
    public HistoricalDate? Until { get; init; }
    public OwnershipStatus Status { get; init; } = OwnershipStatus.Current;
    public OwnershipType? Type { get; init; }
    public string? OtherDescription { get; init; }
}

public sealed record OwnershipTransition(Guid PreviousPeriodId, DateOnly Day);

public sealed class OwnershipPeriod : IRecyclableHistoryEntry
{
    private OwnershipPeriod() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid VehicleId { get; private set; }
    public Guid Version { get; private set; }
    public int? FromYear { get; private set; }
    public int? FromMonth { get; private set; }
    public int? FromDay { get; private set; }
    public int? UntilYear { get; private set; }
    public int? UntilMonth { get; private set; }
    public int? UntilDay { get; private set; }
    public HistoricalDate? From => FromYear is { } year ? new HistoricalDate(year, FromMonth, FromDay) : null;
    public HistoricalDate? Until => UntilYear is { } year ? new HistoricalDate(year, UntilMonth, UntilDay) : null;
    public OwnershipStatus Status { get; private set; }
    public OwnershipType? Type { get; private set; }
    public string? OtherDescription { get; private set; }
    public Guid? TransitionFromPeriodId { get; private set; }
    public DateOnly? TransitionOn { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public Guid? DeletionOperationId { get; private set; }

    public static OwnershipPeriod Create(Guid userId, Guid vehicleId, OwnershipProfile profile, DateTimeOffset now,
        OwnershipTransition? transition = null)
    {
        if (userId == Guid.Empty || vehicleId == Guid.Empty)
            throw new ArgumentException("An ownership period requires a vehicle and its owner.");
        var period = new OwnershipPeriod { Id = Guid.CreateVersion7(), UserId = userId, VehicleId = vehicleId, CreatedAt = now.ToUniversalTime() };
        period.Apply(profile, transition);
        period.Touch(now);
        return period;
    }

    public void Change(OwnershipProfile profile, DateTimeOffset now, OwnershipTransition? transition = null)
    {
        EnsureActive();
        Apply(profile, transition);
        Touch(now);
    }

    public void ClearTransitionReference(DateTimeOffset now)
    {
        if (TransitionFromPeriodId is null)
            return;
        TransitionFromPeriodId = null;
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

    public void Restore(DateTimeOffset now, OwnershipProfile? correctedProfile = null, OwnershipTransition? transition = null)
    {
        if (DeletedAt is null)
            throw new InvalidOperationException("The ownership period is not in the recycle bin.");
        if (correctedProfile is not null)
            Apply(correctedProfile, transition);
        DeletedAt = null;
        DeletionOperationId = null;
        Touch(now);
    }

    public bool IsCurrentOn(DateOnly date) => Status == OwnershipStatus.Current && (From is null || From.Earliest <= date) &&
        (Until is null || Until.Latest >= date);

    public ConfirmedDateInterval? GetKnownInterval() => From is { } start && (Status == OwnershipStatus.Current || Until is not null)
        ? new ConfirmedDateInterval(start, Until) : null;

    public OwnershipProfile GetProfile() => new() { From = From, Until = Until, Status = Status, Type = Type, OtherDescription = OtherDescription };

    private void Apply(OwnershipProfile profile, OwnershipTransition? transition)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.From is { } start)
            _ = new ConfirmedDateInterval(start, profile.Until);
        if (!Enum.IsDefined(profile.Status) || profile.Type is { } type && !Enum.IsDefined(type) ||
            !string.IsNullOrWhiteSpace(profile.OtherDescription) && profile.Type != OwnershipType.Other)
            throw new ArgumentException("The ownership category or status is invalid.", nameof(profile));
        if (transition is not null && (transition.PreviousPeriodId == Guid.Empty || transition.PreviousPeriodId == Id ||
            profile.From is not { Precision: HistoricalDatePrecision.Day } from || from.Earliest != transition.Day))
            throw new ArgumentException("An ownership transition requires a precise starting day and the preceding period.", nameof(transition));

        FromYear = profile.From?.Year;
        FromMonth = profile.From?.Month;
        FromDay = profile.From?.Day;
        UntilYear = profile.Until?.Year;
        UntilMonth = profile.Until?.Month;
        UntilDay = profile.Until?.Day;
        Status = profile.Status;
        Type = profile.Type;
        OtherDescription = OptionalText(profile.OtherDescription);
        TransitionFromPeriodId = transition?.PreviousPeriodId;
        TransitionOn = transition?.Day;
    }

    private void EnsureActive()
    {
        if (DeletedAt is not null)
            throw new InvalidOperationException("The ownership period is in the recycle bin.");
    }

    private void Touch(DateTimeOffset now)
    {
        var timestamp = now.ToUniversalTime();
        UpdatedAt = timestamp < UpdatedAt ? UpdatedAt : timestamp;
        Version = Guid.CreateVersion7();
    }

    private static string? OptionalText(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
