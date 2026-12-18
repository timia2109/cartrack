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

        var yearSources = await (from link in db.CatalogModelYearSources.AsNoTracking()
            join year in db.CatalogModelYears on link.ModelYearId equals year.Id
            join source in db.CatalogSources on link.SourceId equals source.Id
            where year.ModelId == modelId
            orderby source.ExternalId
            select new { link.ModelYearId, Reference = new CatalogModelYearSourceReference(
                new CatalogSourceReference(source.Id, source.ExternalId, source.Name, source.Url, source.License,
                    source.LicenseUrl, source.IsActive), link.IsActive) }).ToArrayAsync(cancellationToken);
        var sourcesByYear = yearSources.ToLookup(link => link.ModelYearId, link => link.Reference);
        var modelYears = await db.CatalogModelYears.AsNoTracking().Where(year => year.ModelId == modelId)
            .OrderBy(year => year.Year).ToArrayAsync(cancellationToken);
        var years = modelYears.Select(year => new CatalogModelYearOption(year.Id, year.Year, year.IsActive,
            sourcesByYear[year.Id].ToArray())).ToArray();

        var links = await (from link in db.CatalogIdentityLinks.AsNoTracking()
            join year in db.CatalogModelYears on link.ModelYearId equals year.Id
            where year.ModelId == modelId
            select new { link.IdentityId, ModelYearId = year.Id, year.Year, link.Relation, IsActive = link.IsActive && year.IsActive,
                link.EvidenceIds }).ToArrayAsync(cancellationToken);
        if (links.Length == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return new CatalogModelDetails(model, years, [], []);
        }

        var identities = await db.CatalogIdentities.AsNoTracking()
            .Where(identity => identity.ManufacturerId == model.ManufacturerId && identity.VehicleTypeId == model.VehicleTypeId)
            .ToArrayAsync(cancellationToken);
        var relevant = CollectRelatedIdentities(identities, links.Select(link => link.IdentityId));
        var activeRelated = CollectRelatedIdentities(identities.Where(identity => identity.IsActive).ToArray(),
            links.Where(link => link.IsActive).Select(link => link.IdentityId));
        var linksByIdentity = links.ToLookup(link => link.IdentityId, link => new CatalogIdentityModelYearLink(link.ModelYearId,
            link.Year, link.Relation, link.IsActive, ReadIds(link.EvidenceIds)));
        var options = identities.Where(identity => relevant.Contains(identity.Id))
            .OrderBy(identity => identity.Kind, StringComparer.Ordinal).ThenBy(identity => identity.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(identity => identity.Id)
            .Select(identity => new CatalogIdentityOption(identity.Id, identity.Kind, identity.Name, identity.ParentId,
                identity.IsActive, model.IsActive && identity.IsActive && activeRelated.Contains(identity.Id),
                identity.AppearanceRevision, identity.BodyStyle, ReadJson(identity.Codes), ReadJson(identity.Years),
                identity.YearBasis, ReadJson(identity.Markets), identity.MarketBasis, ReadIds(identity.EvidenceIds), linksByIdentity[identity.Id]
                    .OrderBy(link => link.Year).ThenBy(link => link.Relation, StringComparer.Ordinal).ToArray()))
            .ToArray();
        var evidenceIds = options.SelectMany(option => option.EvidenceIds.Concat(option.ModelYearLinks.SelectMany(link => link.EvidenceIds)))
            .Distinct(StringComparer.Ordinal).ToArray();
        var evidence = evidenceIds.Length == 0 ? [] : await ReadEvidenceAsync(identities[0].Provider, evidenceIds, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new CatalogModelDetails(model, years, options, evidence);
    }

    private Task<CatalogEvidenceReference[]> ReadEvidenceAsync(string provider, string[] externalIds, CancellationToken cancellationToken) =>
        (from evidence in db.CatalogEvidence.AsNoTracking()
         join metadata in db.CatalogSources on evidence.SourceId equals (Guid?)metadata.Id into sources
         from source in sources.DefaultIfEmpty()
         where evidence.Provider == provider && externalIds.Contains(evidence.ExternalEvidenceId)
         orderby evidence.ExternalEvidenceId
         select new CatalogEvidenceReference(evidence.Id, evidence.ExternalEvidenceId, evidence.ExternalSourceId, evidence.Url,
             evidence.RetrievedAt, evidence.Note, evidence.IsActive, evidence.SourceId.HasValue,
             source == null ? null : new CatalogSourceReference(source.Id, source.ExternalId, source.Name, source.Url,
                 source.License, source.LicenseUrl, source.IsActive))).ToArrayAsync(cancellationToken);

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

    private static string[] ReadIds(string? value) => string.IsNullOrEmpty(value) ? [] : JsonSerializer.Deserialize<string[]>(value) ?? [];

    private static JsonElement? ReadJson(string? value) => string.IsNullOrEmpty(value) ? null : JsonSerializer.Deserialize<JsonElement>(value);
}
