namespace CarTrack.Domain.History;

public enum DrivingUsageType
{
    OwnVehicle, RentalCar, CarSharing, CompanyCar, PoolVehicle, PrivateLoan, TestDrive,
    WorkshopReplacement, DrivingSchool, Event, Other,
}

public sealed record DrivingEventProfile
{
    public HistoricalDate? Date { get; init; }
    public HistoricalDate? EndDate { get; init; }
    public decimal? StartOdometerKm { get; init; }
    public decimal? EndOdometerKm { get; init; }
    public decimal? ManualDistanceKm { get; init; }
    public DrivingUsageType? UsageType { get; init; }
    public string? OtherUsageDescription { get; init; }
    public string? Notes { get; init; }
}

public sealed class DrivingEvent : IRecyclableHistoryEntry
{
    private DrivingEvent() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid VehicleId { get; private set; }
    public Guid Version { get; private set; }
    public int? DateYear { get; private set; }
    public int? DateMonth { get; private set; }
    public int? DateDay { get; private set; }
    public int? EndDateYear { get; private set; }
    public int? EndDateMonth { get; private set; }
    public int? EndDateDay { get; private set; }
    public HistoricalDate? Date => DateYear is { } year ? new HistoricalDate(year, DateMonth, DateDay) : null;
    public HistoricalDate? EndDate => EndDateYear is { } year ? new HistoricalDate(year, EndDateMonth, EndDateDay) : null;
    public decimal? StartOdometerKm { get; private set; }
    public decimal? EndOdometerKm { get; private set; }
    public decimal? ManualDistanceKm { get; private set; }
    public DrivingDistance Distance => DrivingDistance.FromInput(StartOdometerKm, EndOdometerKm, ManualDistanceKm);
    public DrivingUsageType? UsageType { get; private set; }
    public string? OtherUsageDescription { get; private set; }
    public string? Notes { get; private set; }
    public bool OverlapConfirmed { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public Guid? DeletionOperationId { get; private set; }

    public static DrivingEvent Create(Guid userId, Guid vehicleId, DrivingEventProfile profile, DateTimeOffset now,
        bool confirmManualReplacement = false, bool overlapConfirmed = false)
    {
        if (userId == Guid.Empty || vehicleId == Guid.Empty)
            throw new ArgumentException("A driving event requires a vehicle and its owner.");
        var entry = new DrivingEvent { Id = Guid.CreateVersion7(), UserId = userId, VehicleId = vehicleId, CreatedAt = now.ToUniversalTime() };
        entry.Apply(profile, confirmManualReplacement, overlapConfirmed);
        entry.Touch(now);
        return entry;
    }

    public DrivingEvent TransferToDriver(Guid driverId, Guid vehicleId, DateTimeOffset now)
    {
        EnsureActive();
        if (driverId == Guid.Empty || vehicleId == Guid.Empty || driverId == UserId)
            throw new ArgumentException("A different driver and personal vehicle reference are required.");
        var entry = new DrivingEvent { Id = Id, UserId = driverId, VehicleId = vehicleId, CreatedAt = CreatedAt };
        entry.Apply(GetProfile() with { Notes = null }, false, false);
        entry.Touch(now);
        return entry;
    }

    public void Change(DrivingEventProfile profile, DateTimeOffset now, bool confirmManualReplacement = false, bool overlapConfirmed = false)
    {
        EnsureActive();
        Apply(profile, confirmManualReplacement, overlapConfirmed);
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

    public void Restore(DateTimeOffset now, DrivingEventProfile? correction = null, bool confirmManualReplacement = false, bool overlapConfirmed = false)
    {
        if (DeletedAt is null)
            throw new InvalidOperationException("The driving event is not in the recycle bin.");
        if (correction is not null)
            Apply(correction, confirmManualReplacement, overlapConfirmed);
        else
            OverlapConfirmed = overlapConfirmed;
        DeletedAt = null;
        DeletionOperationId = null;
        Touch(now);
    }

    public ConfirmedDateInterval? GetDateInterval() => Date is { } start ? new ConfirmedDateInterval(start, EndDate ?? start) : null;

    public DrivingEventProfile GetProfile() => new()
    {
        Date = Date, EndDate = EndDate, StartOdometerKm = StartOdometerKm, EndOdometerKm = EndOdometerKm,
        ManualDistanceKm = ManualDistanceKm, UsageType = UsageType, OtherUsageDescription = OtherUsageDescription, Notes = Notes,
    };

    private void Apply(DrivingEventProfile profile, bool confirmManualReplacement, bool overlapConfirmed)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.EndDate is not null && profile.Date is null)
            throw new ArgumentException("An end date requires a starting date.", nameof(profile));
        if (profile.Date is { } start)
            _ = new ConfirmedDateInterval(start, profile.EndDate ?? start);
        if (profile.UsageType is { } usage && !Enum.IsDefined(usage) ||
            !string.IsNullOrWhiteSpace(profile.OtherUsageDescription) && profile.UsageType != DrivingUsageType.Other)
            throw new ArgumentException("The driving usage category is invalid.", nameof(profile));
        var distance = DrivingDistance.FromInput(profile.StartOdometerKm, profile.EndOdometerKm, profile.ManualDistanceKm,
            Distance, confirmManualReplacement);

        DateYear = profile.Date?.Year;
        DateMonth = profile.Date?.Month;
        DateDay = profile.Date?.Day;
        EndDateYear = profile.EndDate?.Year;
        EndDateMonth = profile.EndDate?.Month;
        EndDateDay = profile.EndDate?.Day;
        StartOdometerKm = distance.StartOdometerKm;
        EndOdometerKm = distance.EndOdometerKm;
        ManualDistanceKm = distance.ManualDistanceKm;
        UsageType = profile.UsageType;
        OtherUsageDescription = OptionalText(profile.OtherUsageDescription);
        Notes = OptionalText(profile.Notes);
        OverlapConfirmed = overlapConfirmed;
    }

    private void EnsureActive()
    {
        if (DeletedAt is not null)
            throw new InvalidOperationException("The driving event is in the recycle bin.");
    }

    private void Touch(DateTimeOffset now)
    {
        var timestamp = now.ToUniversalTime();
        UpdatedAt = timestamp < UpdatedAt ? UpdatedAt : timestamp;
        Version = Guid.CreateVersion7();
    }

    private static string? OptionalText(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
