using System.Data;
using System.Text.Json;
using CarTrack.Application.Catalog;
using CarTrack.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Catalog;

public sealed class PostgresCatalogModelReader(CarTrackDbContext db) : ICatalogModelReader
{
    public async Task<CatalogModelDetails?> ReadAsync(Guid modelId, CancellationToken cancellationToken)
    {
        // Keep the model, years and identities on one published snapshot even if an import commits during this read.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var model = await (from row in db.CatalogModels.AsNoTracking()
            join manufacturer in db.CatalogManufacturers on row.ManufacturerId equals manufacturer.Id
            join vehicleType in db.CatalogVehicleTypes on row.VehicleTypeId equals vehicleType.Id
            where row.Id == modelId
            select new CatalogModelSummary(row.Id, manufacturer.Id, manufacturer.Name, vehicleType.Id, vehicleType.Name,
                row.Name, row.IsActive && manufacturer.IsActive && vehicleType.IsActive))
            .SingleOrDefaultAsync(cancellationToken);
        if (model is null)
            return null;

        var years = await db.CatalogModelYears.AsNoTracking().Where(year => year.ModelId == modelId)
            .OrderBy(year => year.Year).Select(year => new CatalogModelYearOption(year.Id, year.Year, year.IsActive))
            .ToArrayAsync(cancellationToken);

        var links = await (from link in db.CatalogIdentityLinks.AsNoTracking()
            join year in db.CatalogModelYears on link.ModelYearId equals year.Id
            where year.ModelId == modelId
            select new { link.IdentityId, Link = new CatalogIdentityModelYearLink(year.Id, year.Year, link.Relation, link.IsActive && year.IsActive) })
            .ToArrayAsync(cancellationToken);
        if (links.Length == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return new CatalogModelDetails(model, years, []);
        }

        var identities = await db.CatalogIdentities.AsNoTracking()
            .Where(identity => identity.ManufacturerId == model.ManufacturerId && identity.VehicleTypeId == model.VehicleTypeId)
            .ToArrayAsync(cancellationToken);
        var relevant = CollectRelatedIdentities(identities, links.Select(link => link.IdentityId));
        var activeRelated = CollectRelatedIdentities(identities.Where(identity => identity.IsActive).ToArray(),
            links.Where(link => link.Link.IsActive).Select(link => link.IdentityId));
        var linksByIdentity = links.ToLookup(link => link.IdentityId, link => link.Link);
        var options = identities.Where(identity => relevant.Contains(identity.Id))
            .OrderBy(identity => identity.Kind, StringComparer.Ordinal).ThenBy(identity => identity.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(identity => identity.Id)
            .Select(identity => new CatalogIdentityOption(identity.Id, identity.Kind, identity.Name, identity.ParentId,
                identity.IsActive, model.IsActive && identity.IsActive && activeRelated.Contains(identity.Id), identity.AppearanceRevision, identity.BodyStyle, ReadJson(identity.Codes), ReadJson(identity.Years),
                identity.YearBasis, ReadJson(identity.Markets), identity.MarketBasis, linksByIdentity[identity.Id]
                    .OrderBy(link => link.Year).ThenBy(link => link.Relation, StringComparer.Ordinal).ToArray()))
            .ToArray();
        await transaction.CommitAsync(cancellationToken);
        return new CatalogModelDetails(model, years, options);
    }

    private static HashSet<Guid> CollectRelatedIdentities(CatalogIdentity[] identities, IEnumerable<Guid> linkedIds)
    {
        var byId = identities.ToDictionary(identity => identity.Id);
        var children = identities.ToLookup(identity => identity.ParentId);
        var selected = linkedIds.Where(byId.ContainsKey).ToHashSet();
        var descendants = new Queue<Guid>(selected);
        while (descendants.TryDequeue(out var id))
        {
            foreach (var child in children[id])
                if (selected.Add(child.Id))
                    descendants.Enqueue(child.Id);
        }

        // Ancestors provide context for a linked child. Their unrelated descendants are not additional candidates.
        var ancestors = new Queue<Guid>(selected);
        while (ancestors.TryDequeue(out var id))
        {
            if (byId.TryGetValue(id, out var identity) && identity.ParentId is { } parent && byId.ContainsKey(parent) && selected.Add(parent))
                ancestors.Enqueue(parent);
        }
        return selected;
    }

    private static JsonElement? ReadJson(string? value) => string.IsNullOrEmpty(value) ? null : JsonSerializer.Deserialize<JsonElement>(value);
}
