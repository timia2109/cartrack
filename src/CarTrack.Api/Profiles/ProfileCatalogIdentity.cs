using CarTrack.Application.Catalog;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Api.Profiles;

internal sealed class ProfileCatalogIdentity(CarTrackDbContext db, ICatalogModelReader reader)
{
    public async Task<PortableCatalog?> ExportAsync(Vehicle vehicle, CancellationToken cancellationToken)
    {
        var model = await db.CatalogModels.AsNoTracking().SingleOrDefaultAsync(model => model.Id == vehicle.CatalogModelId, cancellationToken);
        if (model is null) return null;
        var year = await db.CatalogModelYears.AsNoTracking().Where(year => year.Id == vehicle.CatalogModelYearId)
            .Select(year => (long?)year.Year).SingleOrDefaultAsync(cancellationToken);
        async Task<string?> Identity(Guid? id) => await db.CatalogIdentities.AsNoTracking().Where(identity => identity.Id == id && identity.Provider == model.Provider)
            .Select(identity => identity.ExternalIdentityId).SingleOrDefaultAsync(cancellationToken);
        return new(model.Provider, model.ExternalVehicleTypeId, model.ExternalMakeId, model.ExternalModelId, year,
            await Identity(vehicle.CatalogGenerationId), await Identity(vehicle.CatalogFaceliftId));
    }

    public async Task<VehicleProfile> ResolveAsync(VehicleProfile profile, PortableCatalog? catalog, CancellationToken cancellationToken)
    {
        if (catalog is null) return profile;
        var model = await db.CatalogModels.AsNoTracking().SingleOrDefaultAsync(model => model.Provider == catalog.Provider &&
            model.ExternalVehicleTypeId == catalog.VehicleTypeId && model.ExternalMakeId == catalog.MakeId && model.ExternalModelId == catalog.ModelId && model.IsActive, cancellationToken);
        if (model is null) return profile;
        var details = await reader.ReadAsync(model.Id, cancellationToken);
        if (details is null) return profile;
        var year = details.ModelYears.SingleOrDefault(year => year.IsActive && year.Year == catalog.Year && (profile.ModelYear is null || profile.ModelYear == year.Year));
        async Task<Guid?> Identity(string? externalId, string kind)
        {
            if (externalId is null) return null;
            var ids = await db.CatalogIdentities.AsNoTracking().Where(identity => identity.Provider == catalog.Provider &&
                identity.ExternalIdentityId == externalId && identity.ExternalVehicleTypeId == catalog.VehicleTypeId && identity.ExternalMakeId == catalog.MakeId)
                .Select(identity => identity.Id).ToArrayAsync(cancellationToken);
            return details.Identities.SingleOrDefault(identity => ids.Contains(identity.Id) && identity.Kind == kind && identity.IsAvailableForSelection)?.Id;
        }
        var generation = await Identity(catalog.GenerationId, "generation");
        var facelift = await Identity(catalog.FaceliftId, "visual");
        if (generation is not null && facelift is not null)
        {
            var parent = details.Identities.SingleOrDefault(identity => identity.Id == facelift)?.ParentId;
            var visited = new HashSet<Guid>();
            while (parent is { } id && id != generation && visited.Add(id)) parent = details.Identities.SingleOrDefault(identity => identity.Id == id)?.ParentId;
            if (parent != generation) facelift = null;
        }
        return profile with { CatalogModelId = model.Id, CatalogModelYearId = year?.Id, CatalogGenerationId = generation, CatalogFaceliftId = facelift };
    }
}
