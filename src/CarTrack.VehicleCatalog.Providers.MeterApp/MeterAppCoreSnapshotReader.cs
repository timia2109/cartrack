using System.Globalization;
using CarTrack.Application.Catalog;

namespace CarTrack.VehicleCatalog.Providers.MeterApp;

public static class MeterAppCoreSnapshotReader
{
    // The returned sequences read the archive lazily. The archive must stay open until staging finishes.
    public static CatalogCoreSnapshot Read(MeterAppArchive archive, CancellationToken cancellationToken) => new(
        ReadResource(archive, "sources", row => new CatalogSourceRow(row.Text("source_id"),
            row.Text("source_name"), row.Text("source_url"), row.Text("license"), row.OptionalText("license_url"),
            row.Text("region"), row.Text("description"), row.Text("retrieved_at"), row.OptionalText("year_basis"),
            row.Integer("year_from"), row.Integer("year_to"), row.OptionalText("markets")), cancellationToken),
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
    }
}
