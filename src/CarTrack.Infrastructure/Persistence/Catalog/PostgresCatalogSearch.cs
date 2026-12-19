using System.Data;
using CarTrack.Application.Catalog;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Catalog;

public sealed class PostgresCatalogSearch(CarTrackDbContext db) : ICatalogSearch
{
    public async Task<CatalogSearchPage> SearchAsync(string provider, IReadOnlyCollection<Guid> allowedVehicleTypeIds,
        CatalogSearchQuery query, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentOutOfRangeException.ThrowIfLessThan(query.Page, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(query.Limit, 1);
        if (allowedVehicleTypeIds.Count == 0)
            return new CatalogSearchPage([], 0);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var allowedTypes = allowedVehicleTypeIds.ToArray();
        var models = from model in db.CatalogModels.AsNoTracking()
            join manufacturer in db.CatalogManufacturers on model.ManufacturerId equals manufacturer.Id
            join vehicleType in db.CatalogVehicleTypes on model.VehicleTypeId equals vehicleType.Id
            where model.Provider == provider && model.IsActive && manufacturer.IsActive && vehicleType.IsActive &&
                allowedTypes.Contains(vehicleType.Id)
            select new { Model = model, Manufacturer = manufacturer, VehicleType = vehicleType, ExactTokens = 0 };

        if (query.ManufacturerId is { } makeId)
            models = models.Where(row => row.Manufacturer.Id == makeId);
        if (query.ModelId is { } modelId)
            models = models.Where(row => row.Model.Id == modelId);
        if (query.ModelYear is { } modelYear)
            models = models.Where(row => db.CatalogModelYears.Any(year => year.ModelId == row.Model.Id && year.Year == modelYear && year.IsActive));

        var makeAliases = db.CatalogMakeAliases.AsNoTracking().Where(alias => alias.IsActive && alias.Provider == provider);
        var modelAliases = from alias in db.CatalogIdentityAliases.AsNoTracking()
            join identity in db.CatalogIdentities on alias.IdentityId equals identity.Id
            join link in db.CatalogIdentityLinks on identity.Id equals link.IdentityId
            join year in db.CatalogModelYears on link.ModelYearId equals year.Id
            where alias.Provider == provider && alias.IsActive && identity.IsActive && link.IsActive && year.IsActive &&
                (query.ModelYear == null || year.Year == query.ModelYear)
            select new { year.ModelId, alias.Text };

        var tokens = (query.Text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        foreach (var token in tokens.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var exact = EscapeLike(token);
            var partial = $"%{exact}%";
            // Match alias text once per token, then join its identifiers to each candidate.
            // Independent subqueries allow PostgreSQL to use hashed sets instead of repeatedly
            // evaluating correlated identity-graph joins for every catalog model.
            var matchingMakes = makeAliases.Where(alias => EF.Functions.ILike(alias.Text, partial, "\\"))
                .Select(alias => alias.ManufacturerId);
            var matchingModels = modelAliases.Where(alias => EF.Functions.ILike(alias.Text, partial, "\\"))
                .Select(alias => alias.ModelId);
            var exactMakes = makeAliases.Where(alias => EF.Functions.ILike(alias.Text, exact, "\\"))
                .Select(alias => alias.ManufacturerId);
            var exactModels = modelAliases.Where(alias => EF.Functions.ILike(alias.Text, exact, "\\"))
                .Select(alias => alias.ModelId);
            models = models.Where(row =>
                EF.Functions.ILike(row.Manufacturer.Name, partial, "\\") || EF.Functions.ILike(row.Model.Name, partial, "\\") ||
                matchingMakes.Contains(row.Manufacturer.Id) || matchingModels.Contains(row.Model.Id))
                .Select(row => new
                {
                    row.Model, row.Manufacturer, row.VehicleType,
                    ExactTokens = row.ExactTokens + (EF.Functions.ILike(row.Manufacturer.Name, exact, "\\") ||
                        EF.Functions.ILike(row.Model.Name, exact, "\\") ||
                        exactMakes.Contains(row.Manufacturer.Id) || exactModels.Contains(row.Model.Id) ? 1 : 0),
                });
        }

        var phrase = EscapeLike(string.Join(' ', tokens));
        var phraseMakes = makeAliases.Where(alias => EF.Functions.ILike(alias.Text, phrase, "\\")).Select(alias => alias.ManufacturerId);
        var phraseModels = modelAliases.Where(alias => EF.Functions.ILike(alias.Text, phrase, "\\")).Select(alias => alias.ModelId);
        var phraseMakeModel = from alias in makeAliases
            join model in db.CatalogModels on alias.ManufacturerId equals model.ManufacturerId
            where model.IsActive && EF.Functions.ILike(alias.Text + " " + model.Name, phrase, "\\")
            select model.Id;
        var phraseModelMake = from alias in modelAliases
            join model in db.CatalogModels on alias.ModelId equals model.Id
            join manufacturer in db.CatalogManufacturers on model.ManufacturerId equals manufacturer.Id
            where model.IsActive && EF.Functions.ILike(manufacturer.Name + " " + alias.Text, phrase, "\\")
            select model.Id;
        var order = models.OrderByDescending(row => EF.Functions.ILike(row.Model.Name, phrase, "\\") ||
                EF.Functions.ILike(row.Manufacturer.Name, phrase, "\\") ||
                EF.Functions.ILike(row.Manufacturer.Name + " " + row.Model.Name, phrase, "\\") ||
                phraseMakes.Contains(row.Manufacturer.Id) || phraseModels.Contains(row.Model.Id) ||
                phraseMakeModel.Contains(row.Model.Id) || phraseModelMake.Contains(row.Model.Id))
            .ThenByDescending(row => row.ExactTokens)
            .ThenBy(row => row.Manufacturer.Name.ToLower()).ThenBy(row => row.Model.Name.ToLower()).ThenBy(row => row.Model.Id);
        var total = await models.LongCountAsync(cancellationToken);
        var found = await order.Skip(checked((query.Page - 1) * query.Limit)).Take(query.Limit)
            .Select(row => new CatalogModelSummary(row.Model.Id, row.Manufacturer.Id, row.Manufacturer.Name,
                row.VehicleType.Id, row.VehicleType.Name, row.Model.Name, true)).ToArrayAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new CatalogSearchPage(found, total);
    }

    private static string EscapeLike(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);
}
