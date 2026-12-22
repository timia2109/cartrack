using CarTrack.Domain.History;

namespace CarTrack.Domain.Vehicles;

public sealed class HistoricalVinConfirmationRequiredException()
    : InvalidOperationException("Saving a non-modern vehicle identification number requires confirmation.");

public sealed class Vehicle : IRecyclableHistoryEntry
{
    private Vehicle() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid PhysicalVehicleId { get; private set; }
    public PhysicalVehicle PhysicalIdentity { get; private set; } = null!;
    public bool IsHistoricalSnapshot { get; private set; }
    public Guid Version { get; private set; }
    public string ManufacturerName { get; private set; } = null!;
    public string ModelName { get; private set; } = null!;
    public Guid? CatalogModelId { get; private set; }
    public Guid? CatalogGenerationId { get; private set; }
    public Guid? CatalogFaceliftId { get; private set; }
    public Guid? CatalogModelYearId { get; private set; }
    public string? VehicleType { get; private set; }
    public string? GenerationName { get; private set; }
    public string? FaceliftName { get; private set; }
    public string? SeriesCode { get; private set; }
    public int? ModelYear { get; private set; }
    public int? BuildYear { get; private set; }
    public int? FirstRegistrationYear { get; private set; }
    public int? FirstRegistrationMonth { get; private set; }
    public int? FirstRegistrationDay { get; private set; }
    public HistoricalDate? FirstRegistration => FirstRegistrationYear is { } year
        ? new HistoricalDate(year, FirstRegistrationMonth, FirstRegistrationDay) : null;
    public string? Color { get; private set; }
    public string? Trim { get; private set; }
    public string? Vin { get; private set; }
    public string? Hsn { get; private set; }
    public string? Tsn { get; private set; }
    public string? Nickname { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public Guid? DeletionOperationId { get; private set; }

    public static Vehicle Create(Guid userId, VehicleProfile profile, DateTimeOffset now, bool confirmHistoricalVin = false)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("A vehicle must have an owner.", nameof(userId));
        var vehicle = new Vehicle { Id = Guid.CreateVersion7(), UserId = userId, CreatedAt = now.ToUniversalTime() };
        vehicle.PhysicalVehicleId = vehicle.Id;
        vehicle.PhysicalIdentity = PhysicalVehicle.Create(vehicle.Id);
        vehicle.ApplyProfile(profile, confirmHistoricalVin);
        vehicle.Touch(now);
        return vehicle;
    }

    public static Vehicle CreateSharedReference(Guid userId, Vehicle source, DateTimeOffset now)
    {
        if (userId == source.UserId || source.DeletedAt.HasValue)
            throw new ArgumentException("A shared reference requires another active vehicle.");
        var vehicle = new Vehicle
        {
            Id = Guid.CreateVersion7(), UserId = userId, CreatedAt = now.ToUniversalTime(),
            PhysicalVehicleId = source.PhysicalVehicleId,
        };
        vehicle.ApplyProfile(source.GetProfile() with { Nickname = null, Notes = null }, true);
        vehicle.Touch(now);
        return vehicle;
    }

    public void SynchronizeSharedProfile(Vehicle source)
    {
        var shared = source.GetProfile() with { Nickname = Nickname, Notes = Notes };
        if (shared != GetProfile())
            ChangeProfile(shared, source.UpdatedAt, confirmHistoricalVin: true);
    }

    public void DetachPhysicalIdentity(DateTimeOffset now)
    {
        PhysicalIdentity = PhysicalVehicle.Create(Guid.CreateVersion7());
        PhysicalVehicleId = PhysicalIdentity.Id;
        MarkHistoricalSnapshot(now);
    }

    public void MarkHistoricalSnapshot(DateTimeOffset now)
    {
        IsHistoricalSnapshot = true;
        Touch(now);
    }

    public void ChangeProfile(VehicleProfile profile, DateTimeOffset now, bool confirmHistoricalVin = false)
    {
        EnsureActive();
        ApplyProfile(profile, confirmHistoricalVin);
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

    public void Restore(DateTimeOffset now, VehicleProfile? correctedProfile = null, bool confirmHistoricalVin = false)
    {
        if (DeletedAt is null)
            throw new InvalidOperationException("The vehicle is not in the recycle bin.");
        if (correctedProfile is not null)
            ApplyProfile(correctedProfile, confirmHistoricalVin);
        DeletedAt = null;
        DeletionOperationId = null;
        Touch(now);
    }

    public VehicleProfile GetProfile() => new()
    {
        ManufacturerName = ManufacturerName, ModelName = ModelName, CatalogModelId = CatalogModelId,
        CatalogGenerationId = CatalogGenerationId, CatalogFaceliftId = CatalogFaceliftId, CatalogModelYearId = CatalogModelYearId,
        VehicleType = VehicleType, GenerationName = GenerationName, FaceliftName = FaceliftName, SeriesCode = SeriesCode,
        ModelYear = ModelYear, BuildYear = BuildYear, FirstRegistration = FirstRegistration, Color = Color, Trim = Trim,
        Vin = Vin, Hsn = Hsn, Tsn = Tsn, Nickname = Nickname, Notes = Notes,
    };

    private void ApplyProfile(VehicleProfile profile, bool confirmHistoricalVin)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentException.ThrowIfNullOrWhiteSpace(profile.ManufacturerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(profile.ModelName);
        if (profile.ModelYear is < 1 or > 9999 || profile.BuildYear is < 1 or > 9999)
            throw new ArgumentOutOfRangeException(nameof(profile), "Vehicle years must be valid calendar years.");
        if (profile.CatalogModelId is null && (profile.CatalogGenerationId is not null ||
            profile.CatalogFaceliftId is not null || profile.CatalogModelYearId is not null))
            throw new ArgumentException("Catalog options require a catalog model.", nameof(profile));
        var vin = VehicleIdentificationNumber.FromInput(profile.Vin);
        if (vin is { HasModernFormat: false } && vin.NormalizedValue != Vin && !confirmHistoricalVin)
            throw new HistoricalVinConfirmationRequiredException();

        ManufacturerName = profile.ManufacturerName.Trim();
        ModelName = profile.ModelName.Trim();
        CatalogModelId = profile.CatalogModelId;
        CatalogGenerationId = profile.CatalogGenerationId;
        CatalogFaceliftId = profile.CatalogFaceliftId;
        CatalogModelYearId = profile.CatalogModelYearId;
        VehicleType = OptionalText(profile.VehicleType);
        GenerationName = OptionalText(profile.GenerationName);
        FaceliftName = OptionalText(profile.FaceliftName);
        SeriesCode = OptionalText(profile.SeriesCode);
        ModelYear = profile.ModelYear;
        BuildYear = profile.BuildYear;
        FirstRegistrationYear = profile.FirstRegistration?.Year;
        FirstRegistrationMonth = profile.FirstRegistration?.Month;
        FirstRegistrationDay = profile.FirstRegistration?.Day;
        Color = OptionalText(profile.Color);
        Trim = OptionalText(profile.Trim);
        Vin = vin?.NormalizedValue;
        Hsn = OptionalText(profile.Hsn);
        Tsn = OptionalText(profile.Tsn);
        Nickname = OptionalText(profile.Nickname);
        Notes = OptionalText(profile.Notes);
    }

    private void EnsureActive()
    {
        if (DeletedAt is not null)
            throw new InvalidOperationException("The vehicle is in the recycle bin.");
    }

    private void Touch(DateTimeOffset now)
    {
        var timestamp = now.ToUniversalTime();
        UpdatedAt = timestamp < UpdatedAt ? UpdatedAt : timestamp;
        Version = Guid.CreateVersion7();
    }

    private static string? OptionalText(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
