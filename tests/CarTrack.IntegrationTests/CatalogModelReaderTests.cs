using CarTrack.Application.Catalog;
using CarTrack.Domain.Catalog;
using CarTrack.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class CatalogModelReaderTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private const string Provider = "fictional-provider";
    private static readonly string Hash = new('0', 64);

    [Fact]
    public async Task ReturnsDirectModelYearsAndRelatedIdentityHierarchyWithOriginalConditions()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var make = new CatalogManufacturer { Provider = Provider, ExternalId = 1, Name = "Fiktiver Hersteller", ContentHash = Hash };
        var type = new CatalogVehicleType { Provider = Provider, ExternalId = 2, Name = "Fiktiver Typ", ContentHash = Hash };
        var model = new CatalogModel
        {
            Provider = Provider, ExternalModelId = 3, ExternalVehicleTypeId = type.ExternalId, ExternalMakeId = make.ExternalId,
            ManufacturerId = make.Id, VehicleTypeId = type.Id, MakeName = make.Name, Name = "Fiktiv A", ContentHash = Hash,
            FirstYear = 2020, LastYear = 2021, YearCount = 2,
        };
        var firstYear = CreateYear(model, 2020);
        var retiredYear = CreateYear(model, 2021, active: false);
        CatalogIdentity CreateIdentity(string id, string kind, CatalogIdentity? parent = null, bool active = true) => new()
        {
            Provider = Provider, ExternalIdentityId = id, Kind = kind, ManufacturerId = make.Id, ExternalMakeId = make.ExternalId,
            VehicleTypeId = type.Id, ExternalVehicleTypeId = type.ExternalId, Name = id, ExternalParentId = parent?.ExternalIdentityId,
            ParentId = parent?.Id, ContentHash = Hash, IsActive = active,
        };
        var line = CreateIdentity("Fiktive Linie", "line");
        var generation = CreateIdentity("Fiktive Generation", "generation", line);
        generation.Codes = "[\"F1\"]";
        generation.Years = "[2020,2021]";
        generation.YearBasis = "catalog-year";
        generation.EvidenceIds = "[\"fixture-evidence-known\"]";
        var visual = CreateIdentity("Fiktiver Faceliftstand", "visual", generation);
        visual.AppearanceRevision = "facelift";
        var retiredVisual = CreateIdentity("Fiktiver alter Stand", "visual", generation, active: false);
        var sibling = CreateIdentity("Fiktive andere Generation", "generation", line);
        var source = new CatalogSource
        {
            Provider = Provider, ExternalId = "fixture-source", Name = "Fiktive Quelle", Url = "https://example.invalid/source",
            License = "Fixture license", LicenseUrl = "https://example.invalid/license", Region = "World", Description = "Fiktive Daten",
            RetrievedAt = "2026-12-17", YearFrom = 2020, YearTo = 2021, ContentHash = Hash,
        };
        var knownEvidence = new CatalogEvidence
        {
            Provider = Provider, ExternalEvidenceId = "fixture-evidence-known", ExternalSourceId = source.ExternalId,
            SourceId = source.Id, Url = "https://example.invalid/known", RetrievedAt = "2026-12-17", Note = "Fiktiver Beleg", ContentHash = Hash,
        };
        var missingEvidence = new CatalogEvidence
        {
            Provider = Provider, ExternalEvidenceId = "fixture-evidence-missing", ExternalSourceId = "fixture-missing-source",
            Url = "https://example.invalid/missing", RetrievedAt = "2026-12-17", Note = "Fiktiver Beleg", ContentHash = Hash,
        };
        var yearSource = new CatalogModelYearSource
        {
            Provider = Provider, Year = firstYear.Year, ExternalModelId = firstYear.ExternalModelId,
            ExternalVehicleTypeId = firstYear.ExternalVehicleTypeId, ExternalSourceId = source.ExternalId,
            ModelYearId = firstYear.Id, SourceId = source.Id, ContentHash = Hash,
        };
        var modelLink = CreateLink(generation, firstYear);
        modelLink.EvidenceIds = "[\"fixture-evidence-missing\"]";
        db.AddRange(make, type, model, firstYear, retiredYear, line, generation, visual, retiredVisual, sibling,
            source, knownEvidence, missingEvidence, yearSource, modelLink, CreateLink(generation, retiredYear));
        await db.SaveChangesAsync(CancellationToken);
        db.ChangeTracker.Clear();

        var reader = scope.ServiceProvider.GetRequiredService<ICatalogModelReader>();
        var details = Assert.IsType<CatalogModelDetails>(await reader.ReadAsync(model.Id, CancellationToken));
        Assert.Equal(model.Id, details.Model.Id);
        Assert.Equal(make.Name, details.Model.Manufacturer);
        Assert.Equal(type.Name, details.Model.VehicleType);
        Assert.Equal(new[] { firstYear.Id, retiredYear.Id }, details.ModelYears.Select(year => year.Id));
        Assert.False(details.ModelYears[1].IsActive);
        Assert.Equal("Fixture license", Assert.Single(details.ModelYears[0].Sources).Source.License);
        Assert.DoesNotContain(details.Identities, identity => identity.Id == sibling.Id);
        Assert.Contains(details.Identities, identity => identity.Id == line.Id);
        var generationOption = Assert.Single(details.Identities, identity => identity.Id == generation.Id);
        Assert.Equal(line.Id, generationOption.ParentId);
        Assert.Equal("catalog-year", generationOption.YearBasis);
        Assert.Equal("F1", generationOption.Codes!.Value[0].GetString());
        Assert.Equal(2020, generationOption.Years!.Value[0].GetInt32());
        Assert.True(generationOption.ModelYearLinks[0].IsActive);
        Assert.False(generationOption.ModelYearLinks[1].IsActive);
        Assert.Equal(knownEvidence.ExternalEvidenceId, Assert.Single(generationOption.EvidenceIds));
        Assert.Equal(missingEvidence.ExternalEvidenceId, Assert.Single(generationOption.ModelYearLinks[0].EvidenceIds));
        var resolved = Assert.Single(details.Evidence, evidence => evidence.Id == knownEvidence.Id);
        Assert.True(resolved.HasSourceMetadata);
        Assert.Equal(source.LicenseUrl, resolved.Source!.LicenseUrl);
        var unresolved = Assert.Single(details.Evidence, evidence => evidence.Id == missingEvidence.Id);
        Assert.False(unresolved.HasSourceMetadata);
        Assert.Equal(missingEvidence.ExternalSourceId, unresolved.ExternalSourceId);
        Assert.Equal(missingEvidence.Url, unresolved.Url);
        Assert.Null(unresolved.Source);
        var faceliftOption = Assert.Single(details.Identities, identity => identity.Id == visual.Id);
        Assert.True(faceliftOption.IsAvailableForSelection);
        Assert.Equal(generation.Id, faceliftOption.ParentId);
        Assert.Null(faceliftOption.Years);
        Assert.Empty(faceliftOption.ModelYearLinks);
        Assert.False(Assert.Single(details.Identities, identity => identity.Id == retiredVisual.Id).IsAvailableForSelection);
        Assert.Null(await reader.ReadAsync(Guid.CreateVersion7(), CancellationToken));
    }

    private static CatalogModelYear CreateYear(CatalogModel model, long year, bool active = true) => new()
    {
        Provider = Provider, ExternalModelId = model.ExternalModelId, ExternalVehicleTypeId = model.ExternalVehicleTypeId,
        ExternalMakeId = model.ExternalMakeId, ModelId = model.Id, Year = year, ContentHash = Hash, IsActive = active,
    };

    private static CatalogIdentityLink CreateLink(CatalogIdentity identity, CatalogModelYear year) => new()
    {
        Provider = Provider, IdentityId = identity.Id, ExternalIdentityId = identity.ExternalIdentityId,
        Year = year.Year, ExternalModelId = year.ExternalModelId, ExternalVehicleTypeId = year.ExternalVehicleTypeId,
        ExternalMakeId = year.ExternalMakeId, ModelYearId = year.Id, Relation = "describes", ContentHash = Hash,
    };
}
