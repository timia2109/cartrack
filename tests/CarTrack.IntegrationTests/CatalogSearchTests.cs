using CarTrack.Application.Catalog;
using CarTrack.Domain.Catalog;
using CarTrack.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class CatalogSearchTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private const string Provider = "fictional-provider";
    private static readonly string Hash = new('0', 64);

    [Fact]
    public async Task CombinesTermsAndAliasesBeforeRankingAndPagingDistinctActiveModels()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var make = Make(Provider, 1, "Fiktiv Motor");
        var otherMake = Make(Provider, 2, "Fiktiv Andere");
        var type = Type(Provider, 2, "Fiktiver Pkw");
        var disabledType = Type(Provider, 5, "Fiktiver Bus");
        var exact = Model(make, type, 1, "Raven");
        var partial = Model(make, type, 2, "Raven Plus");
        var another = Model(otherMake, type, 3, "Raven");
        var disabled = Model(make, disabledType, 4, "Raven");
        var retired = Model(make, type, 5, "Raven Extra", active: false);
        var literal = Model(make, type, 6, "Alpha%_\\");
        var similar = Model(make, type, 7, "AlphaXYZ");
        var foreignMake = Make("other-provider", 1, "Fiktiv Motor");
        var foreignType = Type("other-provider", 2, "Fiktiver Pkw");
        var foreignModel = Model(foreignMake, foreignType, 1, "Raven");
        var year2020 = Year(exact, 2020);
        var year2021 = Year(exact, 2021);
        var partialYear = Year(partial, 2021);
        var identity = new CatalogIdentity
        {
            Provider = Provider, ExternalIdentityId = "fixture-raven", Kind = "line", Name = "Fiktive Linie",
            ManufacturerId = make.Id, VehicleTypeId = type.Id, ExternalMakeId = make.ExternalId, ExternalVehicleTypeId = type.ExternalId,
            ContentHash = Hash,
        };
        db.AddRange(make, otherMake, type, disabledType, exact, partial, another, disabled, retired, literal, similar,
            foreignMake, foreignType, foreignModel, year2020, year2021, partialYear, identity);
        db.AddRange(new CatalogMakeAlias
        {
            Provider = Provider, ExternalAliasId = 1, Text = "FM", ManufacturerId = make.Id, ExternalMakeId = make.ExternalId, ContentHash = Hash,
        }, new CatalogIdentityAlias
        {
            Provider = Provider, ExternalAliasId = 1, Text = "Ravencar", IdentityId = identity.Id, ExternalIdentityId = identity.ExternalIdentityId,
            Kind = "alternate", ContentHash = Hash,
        }, new CatalogIdentityAlias
        {
            Provider = Provider, ExternalAliasId = 2, Text = "Archived alias", IdentityId = identity.Id, ExternalIdentityId = identity.ExternalIdentityId,
            Kind = "alternate", ContentHash = Hash, IsActive = false,
        }, Link(identity, year2020), Link(identity, year2021));
        await db.SaveChangesAsync(CancellationToken);

        var search = scope.ServiceProvider.GetRequiredService<ICatalogSearch>();
        Guid[] allowed = [type.Id, foreignType.Id];
        Task<CatalogSearchPage> Find(string? text, Guid? makeId = null, Guid? modelId = null, int? year = null, int page = 1, int limit = 25) =>
            search.SearchAsync(Provider, allowed, new CatalogSearchQuery(text, makeId, modelId, year, page, limit), CancellationToken);
        var all = await Find("fm RAVEN");
        Assert.Equal(2, all.Total);
        Assert.Equal(new[] { exact.Id, partial.Id }, all.Models.Select(model => model.Id));
        Assert.Equal(make.Name, all.Models[0].Manufacturer);
        Assert.Equal("Raven", all.Models[0].Name);
        var first = await Find("Raven fm", page: 1, limit: 1);
        var second = await Find("Raven fm", page: 2, limit: 1);
        Assert.Equal(exact.Id, Assert.Single(first.Models).Id);
        Assert.Equal(partial.Id, Assert.Single(second.Models).Id);
        Assert.Equal(first.Total, second.Total);
        Assert.Equal(exact.Id, Assert.Single((await Find("fm ravencar")).Models).Id);
        Assert.Empty((await Find("fm ravencar", year: 2019)).Models);
        Assert.Empty((await Find("Archived alias")).Models);
        Assert.Empty((await Find("Raven nonexistent")).Models);
        Assert.Equal(exact.Id, Assert.Single((await Find("Raven", makeId: make.Id, year: 2020)).Models).Id);
        Assert.Equal(partial.Id, Assert.Single((await Find(null, modelId: partial.Id)).Models).Id);
        Assert.Equal(literal.Id, Assert.Single((await Find("%_\\")).Models).Id);
        Assert.Empty((await search.SearchAsync(Provider, [], new CatalogSearchQuery(null, null, null, null, 1, 25), CancellationToken)).Models);
    }

    private static CatalogManufacturer Make(string provider, long id, string name) => new()
    {
        Provider = provider, ExternalId = id, Name = name, ContentHash = Hash,
    };

    private static CatalogVehicleType Type(string provider, long id, string name) => new()
    {
        Provider = provider, ExternalId = id, Name = name, ContentHash = Hash,
    };

    private static CatalogModel Model(CatalogManufacturer manufacturer, CatalogVehicleType type, long id, string name, bool active = true) => new()
    {
        Provider = manufacturer.Provider, ExternalModelId = id, ExternalVehicleTypeId = type.ExternalId,
        ExternalMakeId = manufacturer.ExternalId, ManufacturerId = manufacturer.Id, VehicleTypeId = type.Id,
        MakeName = manufacturer.Name, Name = name, FirstYear = 2020, LastYear = 2021, YearCount = 2, ContentHash = Hash, IsActive = active,
    };

    private static CatalogModelYear Year(CatalogModel model, long year) => new()
    {
        Provider = model.Provider, ExternalModelId = model.ExternalModelId, ExternalVehicleTypeId = model.ExternalVehicleTypeId,
        ExternalMakeId = model.ExternalMakeId, ModelId = model.Id, Year = year, ContentHash = Hash,
    };

    private static CatalogIdentityLink Link(CatalogIdentity identity, CatalogModelYear year) => new()
    {
        Provider = identity.Provider, IdentityId = identity.Id, ExternalIdentityId = identity.ExternalIdentityId,
        Year = year.Year, ExternalModelId = year.ExternalModelId, ExternalVehicleTypeId = year.ExternalVehicleTypeId,
        ExternalMakeId = year.ExternalMakeId, ModelYearId = year.Id, Relation = "describes", ContentHash = Hash,
    };
}
