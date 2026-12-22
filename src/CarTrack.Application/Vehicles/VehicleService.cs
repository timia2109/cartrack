using CarTrack.Application.Catalog;
using CarTrack.Application.History;
using CarTrack.Domain.History;
using CarTrack.Domain.Vehicles;

namespace CarTrack.Application.Vehicles;

public sealed record VehicleWriteResult(Vehicle Vehicle, IReadOnlyList<string> Warnings);

public sealed class VehicleService(IVehicleStore store, ICatalogModelReader catalog, HistoryCalendar calendar, TimeProvider timeProvider,
    IVehicleHistoryLock historyLock)
{
    public Task<VehiclePage> ReadActiveAsync(Guid userId, int offset, int limit, CancellationToken cancellationToken) =>
        store.ReadActiveAsync(userId, calendar.Today, offset, limit, cancellationToken);

    public Task<Vehicle?> FindActiveAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken) =>
        store.FindActiveAsync(userId, vehicleId, cancellationToken);

    public async Task<VehicleWriteResult> CreateAsync(Guid userId, VehicleProfile profile, bool confirmHistoricalVin,
        CancellationToken cancellationToken)
    {
        var result = await PrepareNewAsync(userId, profile, confirmHistoricalVin, cancellationToken);
        store.Add(result.Vehicle);
        await store.SaveAsync(result.Vehicle, cancellationToken);
        return result;
    }

    internal async Task<VehicleWriteResult> PrepareNewAsync(Guid userId, VehicleProfile profile, bool confirmHistoricalVin,
        CancellationToken cancellationToken)
    {
        var prepared = await PrepareProfileAsync(profile, null, cancellationToken);
        var warnings = ValidateDates(prepared);
        return new VehicleWriteResult(Vehicle.Create(userId, prepared, timeProvider.GetUtcNow(), confirmHistoricalVin), warnings);
    }

    public async Task<VehicleWriteResult?> UpdateAsync(Guid userId, Guid vehicleId, Guid version, VehicleProfile profile,
        bool confirmHistoricalVin, CancellationToken cancellationToken)
    {
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null)
            return null;
        var vehicle = transaction.Vehicle;
        if (vehicle.Version != version)
            throw new VehicleVersionConflictException();

        var prepared = await PrepareProfileAsync(profile, vehicle.GetProfile(), cancellationToken);
        if (vehicle.IsHistoricalSnapshot && (prepared with { Nickname = vehicle.Nickname, Notes = vehicle.Notes }) != vehicle.GetProfile())
            throw new VehicleValidationException("historical_vehicle_readonly");
        var warnings = ValidateDates(prepared);
        vehicle.ChangeProfile(prepared, timeProvider.GetUtcNow(), confirmHistoricalVin);
        await store.SaveAsync(vehicle, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new VehicleWriteResult(vehicle, warnings);
    }

    private async Task<VehicleProfile> PrepareProfileAsync(VehicleProfile profile, VehicleProfile? previous, CancellationToken cancellationToken)
    {
        if (profile.CatalogModelId is not { } modelId)
            return profile;
        // Existing references and snapshots remain editable even when an upstream relationship changes later.
        if (previous?.CatalogModelId == modelId && previous.CatalogModelYearId == profile.CatalogModelYearId &&
            previous.CatalogGenerationId == profile.CatalogGenerationId && previous.CatalogFaceliftId == profile.CatalogFaceliftId &&
            (profile.CatalogModelYearId is null || previous.ModelYear == profile.ModelYear))
            return profile;
        var details = await catalog.ReadAsync(modelId, cancellationToken) ?? throw InvalidReference();
        var sameModel = previous?.CatalogModelId == modelId;
        if (!sameModel)
        {
            if (!details.Model.IsActive)
                throw InvalidReference();
            profile = profile with
            {
                ManufacturerName = details.Model.Manufacturer, ModelName = details.Model.Name,
                VehicleType = details.Model.VehicleType,
            };
        }
        if (profile.CatalogModelYearId is { } yearId)
        {
            var year = details.ModelYears.SingleOrDefault(option => option.Id == yearId) ?? throw InvalidReference();
            if ((!sameModel || previous?.CatalogModelYearId != yearId) && !year.IsActive ||
                year.Year is < 1 or > 9999 || profile.ModelYear is { } enteredYear && enteredYear != year.Year)
                throw InvalidReference();
            profile = profile with { ModelYear = (int)year.Year };
        }
        if (profile.CatalogGenerationId is { } generationId)
        {
            var generation = FindIdentity(details, generationId, "generation", sameModel && previous?.CatalogGenerationId == generationId);
            if (!sameModel || previous?.CatalogGenerationId != generationId)
                profile = profile with { GenerationName = generation.Name };
        }
        if (profile.CatalogFaceliftId is { } faceliftId)
        {
            var facelift = FindIdentity(details, faceliftId, "visual", sameModel && previous?.CatalogFaceliftId == faceliftId);
            if (profile.CatalogGenerationId is { } selectedGeneration && !HasAncestor(details, facelift, selectedGeneration))
                throw InvalidReference();
            if (!sameModel || previous?.CatalogFaceliftId != faceliftId)
                profile = profile with { FaceliftName = facelift.Name };
        }
        return profile;
    }

    private static CatalogIdentityOption FindIdentity(CatalogModelDetails details, Guid id, string kind, bool alreadySelected)
    {
        var identity = details.Identities.SingleOrDefault(option => option.Id == id && option.Kind == kind);
        if (identity is null || !alreadySelected && !identity.IsAvailableForSelection)
            throw InvalidReference();
        return identity;
    }

    private static bool HasAncestor(CatalogModelDetails details, CatalogIdentityOption identity, Guid ancestorId)
    {
        var byId = details.Identities.ToDictionary(option => option.Id);
        var visited = new HashSet<Guid>();
        var parent = identity.ParentId;
        while (parent is { } id && visited.Add(id) && byId.TryGetValue(id, out var current))
        {
            if (id == ancestorId)
                return true;
            parent = current.ParentId;
        }
        return false;
    }

    private IReadOnlyList<string> ValidateDates(VehicleProfile profile)
    {
        if (profile.BuildYear is { } buildYear && calendar.IsDefinitelyFuture(new HistoricalDate(buildYear)) ||
            profile.FirstRegistration is { } registration && calendar.IsDefinitelyFuture(registration))
            throw new VehicleValidationException("future_vehicle_date");
        if (profile.BuildYear is { } year && profile.FirstRegistration is { } firstRegistration && firstRegistration.Year < year)
            return ["registration_before_build_year"];
        return [];
    }

    private static VehicleValidationException InvalidReference() => new("invalid_catalog_reference");
}
