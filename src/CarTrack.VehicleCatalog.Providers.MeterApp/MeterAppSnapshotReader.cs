using System.Globalization;
using System.Text.Json;
using CarTrack.Application.Catalog;

namespace CarTrack.VehicleCatalog.Providers.MeterApp;

public static class MeterAppSnapshotReader
{
    // The returned sequences read the archive lazily. The archive must stay open until staging finishes.
    public static CatalogCoreSnapshot ReadCore(MeterAppArchive archive, CancellationToken cancellationToken) => new(
        ReadResource(archive, "sources", row => new CatalogSourceRow(row.Text("source_id"),
            row.Text("source_name"), row.Text("source_url"), row.Text("license"), row.OptionalText("license_url"),
            row.Text("region"), row.Text("description"), row.Text("retrieved_at"), row.OptionalText("year_basis"),
            row.Integer("year_from"), row.Integer("year_to"), row.OptionalStringArray("markets")), cancellationToken),
        ReadResource(archive, "vehicle_types", row => new CatalogVehicleTypeRow(row.Integer("vehicle_type_id"),
            row.Text("vehicle_type_name")), cancellationToken),
        ReadResource(archive, "makes", row => new CatalogManufacturerRow(row.Integer("make_id"),
            row.Text("make_name")), cancellationToken),
        ReadResource(archive, "models", row => new CatalogModelRow(row.Integer("model_id"),
            row.Integer("vehicle_type_id"), row.Integer("make_id"), row.Text("make_name"), row.Text("model_name"),
            row.Integer("first_year"), row.Integer("last_year"), row.Integer("year_count")), cancellationToken),
        ReadResource(archive, "model_years", row => new CatalogModelYearRow(row.Integer("year"),
            row.Integer("model_id"), row.Integer("vehicle_type_id"), row.Integer("make_id")), cancellationToken),
        ReadResource(archive, "model_year_sources", row => new CatalogModelYearSourceRow(row.Integer("year"),
            row.Integer("model_id"), row.Integer("vehicle_type_id"), row.Text("source_id")), cancellationToken));

    public static CatalogGraphSnapshot ReadGraph(MeterAppArchive archive, CancellationToken cancellationToken) => new(
        ReadCore(archive, cancellationToken),
        ReadResource(archive, "model_year_markets", row => new CatalogModelYearMarketRow(row.Integer("year"),
            row.Integer("model_id"), row.Integer("vehicle_type_id"), row.Text("market")), cancellationToken),
        ReadResource(archive, "market_reviewed_makes", row => new CatalogReviewedMakeRow(row.Integer("make_id"),
            row.Integer("year_from"), row.Integer("year_to"), row.Text("reviewed_at")), cancellationToken),
        ReadResource(archive, "market_line_names", row => new CatalogMarketLineRow(row.Integer("make_id"),
            row.Integer("line"), row.Text("model_name")), cancellationToken),
        ReadResource(archive, "market_offers", row => new CatalogMarketOfferRow(row.Text("offer_id"), row.Integer("make_id"),
            row.Integer("year_from"), row.Integer("year_to"), row.OptionalStringArray("markets"),
            row.OptionalStringArray("model_names")), cancellationToken),
        ReadResource(archive, "identities", row => new CatalogIdentityRow(row.Text("identity_id"), row.Text("kind"),
            row.Integer("make_id"), row.Integer("vehicle_type_id"), row.Text("name"), row.OptionalText("parent_id"),
            row.OptionalText("body_style"), row.OptionalText("appearance_revision"), row.OptionalStringArray("names"),
            row.OptionalStringArray("codes"), row.OptionalJsonObject("specification"), row.OptionalStringArray("exterior_differences"),
            row.Conditions()), cancellationToken),
        ReadResource(archive, "identity_links", row => new CatalogIdentityLinkRow(row.Text("identity_id"), row.Integer("year"),
            row.Integer("model_id"), row.Integer("vehicle_type_id"), row.Integer("make_id"), row.Text("relation"),
            row.OptionalStringArray("evidence_ids")), cancellationToken),
        ReadResource(archive, "identity_aliases", row => new CatalogIdentityAliasRow(row.Integer("alias"), row.Text("text"),
            row.Text("identity_id"), row.Text("kind"), row.Conditions()), cancellationToken),
        ReadResource(archive, "make_aliases", row => new CatalogMakeAliasRow(row.Integer("alias"), row.Text("text"),
            row.Integer("make_id"), row.Conditions()), cancellationToken),
        ReadResource(archive, "visual_compatibility", row => new CatalogVisualCompatibilityRow(row.Text("rule_id"),
            row.Text("requested_identity_id"), row.Text("asset_identity_id"), row.Text("decision"), row.Text("rationale"),
            row.Text("reviewed_by"), row.Text("reviewed_at"), row.Text("revision"), row.Conditions()), cancellationToken),
        ReadResource(archive, "evidence", row => new CatalogEvidenceRow(row.Text("evidence_id"), row.Text("source_id"),
            row.Text("url"), row.Text("retrieved_at"), row.Text("note")), cancellationToken));

    private static IEnumerable<T> ReadResource<T>(MeterAppArchive archive, string name, Func<Row, T> map,
        CancellationToken cancellationToken)
    {
        var resource = archive.Manifest.Resources[name];
        var columns = resource.Fields.Select((field, index) => (field.Name, Index: index))
            .ToDictionary(field => field.Name, field => field.Index, StringComparer.Ordinal);

        using var stream = archive.OpenResource(name);
        foreach (var values in MeterAppCsv.ReadRows(stream, resource, cancellationToken))
            yield return map(new Row(columns, values));
    }

    private readonly record struct Row(IReadOnlyDictionary<string, int> Columns, string[] Values)
    {
        public string Text(string name) => Values[Columns[name]];
        public string? OptionalText(string name) => Columns.TryGetValue(name, out var index) ? Values[index] : null;
        public long Integer(string name) => long.Parse(Text(name), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

        public CatalogIdentityConditions Conditions() => new(OptionalIntegerArray("years"), OptionalStringArray("markets"),
            OptionalText("year_basis"), OptionalText("market_basis"), OptionalStringArray("evidence_ids"));

        public string? OptionalStringArray(string name) => OptionalJson(name, JsonValueKind.Array,
            value => value.ValueKind == JsonValueKind.String);

        private string? OptionalIntegerArray(string name) => OptionalJson(name, JsonValueKind.Array,
            value => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _));

        public string? OptionalJsonObject(string name) => OptionalJson(name, JsonValueKind.Object);

        private string? OptionalJson(string name, JsonValueKind kind, Func<JsonElement, bool>? validateItem = null)
        {
            var value = OptionalText(name);
            if (string.IsNullOrEmpty(value))
                return value;

            try
            {
                using var document = JsonDocument.Parse(value, new JsonDocumentOptions { AllowDuplicateProperties = false });
                if (document.RootElement.ValueKind != kind || (validateItem is not null &&
                    !document.RootElement.EnumerateArray().All(validateItem)))
                    throw new InvalidDataException($"Invalid structured MeterApp field: {name}.");
                return value;
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException($"Malformed structured MeterApp field: {name}.", exception);
            }
        }
    }
}
