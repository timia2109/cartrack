using System.Text.Json;

namespace CarTrack.VehicleCatalog.Providers.MeterApp;

public sealed record MeterAppField(string Name, string Type, bool Required);

public sealed record MeterAppResource(string Name, string Path, long RowCount, string Sha256,
    IReadOnlyList<MeterAppField> Fields, IReadOnlyList<string> PrimaryKey);

public sealed class MeterAppManifest
{
    private static readonly Dictionary<string, ResourceSchema> Schemas = new(StringComparer.Ordinal)
    {
        ["sources"] = new(["source_id"],
            ["source_id", "source_name", "source_url", "license", "region", "description", "retrieved_at"],
            ["year_from", "year_to"], ["license_url", "year_basis", "markets"]),
        ["vehicle_types"] = new(["vehicle_type_id"], ["vehicle_type_name"], ["vehicle_type_id"], []),
        ["makes"] = new(["make_id"], ["make_name"], ["make_id"], []),
        ["models"] = new(["model_id", "vehicle_type_id"], ["make_name", "model_name"],
            ["model_id", "vehicle_type_id", "make_id", "first_year", "last_year", "year_count"], []),
        ["model_years"] = new(["year", "model_id", "vehicle_type_id"], [],
            ["year", "model_id", "vehicle_type_id", "make_id"], []),
        ["model_year_sources"] = new(["year", "model_id", "vehicle_type_id", "source_id"], ["source_id"],
            ["year", "model_id", "vehicle_type_id"], []),
        ["model_year_markets"] = new(["year", "model_id", "vehicle_type_id", "market"], ["market"],
            ["year", "model_id", "vehicle_type_id"], []),
        ["market_reviewed_makes"] = new(["make_id"], ["reviewed_at"], ["make_id", "year_from", "year_to"], []),
        ["market_line_names"] = new(["make_id", "line", "model_name"], ["model_name"], ["make_id", "line"], []),
        ["market_offers"] = new(["offer_id"], ["offer_id"], ["make_id", "year_from", "year_to"], ["markets", "model_names"]),
        ["identities"] = new(["identity_id"], ["identity_id", "kind", "name"], ["make_id", "vehicle_type_id"],
            ["parent_id", "body_style", "appearance_revision", "names", "codes", "specification", "exterior_differences",
                "years", "markets", "year_basis", "market_basis", "evidence_ids"]),
        ["identity_links"] = new(["identity_id", "year", "model_id", "vehicle_type_id", "relation"], ["identity_id", "relation"],
            ["year", "model_id", "vehicle_type_id", "make_id"], ["evidence_ids"]),
        ["identity_aliases"] = new(["alias"], ["text", "identity_id", "kind"], ["alias"],
            ["years", "markets", "year_basis", "market_basis", "evidence_ids"]),
        ["make_aliases"] = new(["alias"], ["text"], ["alias", "make_id"], ["years", "markets", "year_basis", "market_basis", "evidence_ids"]),
        ["visual_compatibility"] = new(["rule_id"], ["rule_id", "requested_identity_id", "asset_identity_id", "decision", "rationale",
            "reviewed_by", "reviewed_at", "revision"], [], ["years", "markets", "year_basis", "market_basis", "evidence_ids"]),
        ["evidence"] = new(["evidence_id"], ["evidence_id", "source_id", "url", "retrieved_at", "note"], [], []),
    };

    private MeterAppManifest(string version, IReadOnlyDictionary<string, MeterAppResource> resources)
    {
        Version = version;
        Resources = resources;
    }

    public string Version { get; }
    public IReadOnlyDictionary<string, MeterAppResource> Resources { get; }

    public static async Task<MeterAppManifest> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        try
        {
            using var document = await JsonDocument.ParseAsync(stream,
                new JsonDocumentOptions { AllowDuplicateProperties = false }, cancellationToken);
            var root = document.RootElement;
            if (ReadText(root, "name") != "vehicle-db")
                throw new InvalidDataException("Unexpected MeterApp data package.");

            var version = ReadText(root, "version");
            var resources = new Dictionary<string, MeterAppResource>(StringComparer.Ordinal);
            foreach (var item in root.GetProperty("resources").EnumerateArray())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var resource = ParseResource(item);
                if (!resources.TryAdd(resource.Name, resource))
                    throw new InvalidDataException("Duplicate MeterApp resource.");
            }

            foreach (var (name, schema) in Schemas)
            {
                if (!resources.TryGetValue(name, out var resource) || !MatchesSchema(resource, schema))
                    throw new InvalidDataException($"Missing or incompatible MeterApp resource: {name}.");
            }
            if (resources.Count != Schemas.Count)
                throw new InvalidDataException("Unsupported MeterApp resource.");

            return new MeterAppManifest(version, resources.AsReadOnly());
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException("Malformed MeterApp manifest.", exception);
        }
    }

    private static bool MatchesSchema(MeterAppResource resource, ResourceSchema schema)
    {
        if (!resource.PrimaryKey.SequenceEqual(schema.Keys))
            return false;

        var fields = resource.Fields.ToDictionary(field => field.Name, StringComparer.Ordinal);
        return schema.RequiredStrings.All(name => fields.TryGetValue(name, out var field) && field.Required && field.Type == "string") &&
            schema.RequiredIntegers.All(name => fields.TryGetValue(name, out var field) && field.Required && field.Type == "integer") &&
            schema.OptionalStrings.All(name => !fields.TryGetValue(name, out var field) || field.Type == "string") &&
            resource.Fields.All(field => schema.RequiredStrings.Contains(field.Name) || schema.RequiredIntegers.Contains(field.Name) ||
                schema.OptionalStrings.Contains(field.Name));
    }

    private static MeterAppResource ParseResource(JsonElement item)
    {
        var name = ReadText(item, "name");
        var path = ReadText(item, "path");
        if (!IsIdentifier(name) || path != $"csv/{name}.csv")
            throw new InvalidDataException("Unsafe MeterApp resource path.");

        var rows = item.GetProperty("rows").GetInt64();
        var digest = ReadText(item, "sha256");
        if (rows < 0 || digest.Length != 64 || !digest.All(Uri.IsHexDigit))
            throw new InvalidDataException("Invalid MeterApp resource count or SHA-256 digest.");

        var schema = item.GetProperty("schema");
        var fields = schema.GetProperty("fields").EnumerateArray().Select(ParseField).ToArray();
        if (fields.Length == 0 || fields.Select(field => field.Name).Distinct(StringComparer.Ordinal).Count() != fields.Length)
            throw new InvalidDataException("Empty or duplicate MeterApp fields.");

        var primaryKey = schema.GetProperty("primaryKey").EnumerateArray().Select(key => key.GetString()).ToArray();
        if (primaryKey.Length == 0 || primaryKey.Distinct(StringComparer.Ordinal).Count() != primaryKey.Length ||
            primaryKey.Any(key => !fields.Any(field => field.Name == key && field.Required)))
            throw new InvalidDataException("Invalid MeterApp primary key.");

        return new MeterAppResource(name, path, rows, digest.ToLowerInvariant(), Array.AsReadOnly(fields),
            Array.AsReadOnly(primaryKey.Select(key => key!).ToArray()));
    }

    private static MeterAppField ParseField(JsonElement field)
    {
        var name = ReadText(field, "name");
        var type = ReadText(field, "type");
        if (!IsIdentifier(name))
            throw new InvalidDataException("Invalid MeterApp field name.");

        var required = field.TryGetProperty("constraints", out var constraints) &&
            constraints.TryGetProperty("required", out var value) && value.GetBoolean();
        return new MeterAppField(name, type, required);
    }

    private static string ReadText(JsonElement element, string property)
    {
        var value = element.GetProperty(property).GetString();
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidDataException("Missing required MeterApp manifest text.");
        return value;
    }

    private static bool IsIdentifier(string value) => value.Length > 0 && char.IsAsciiLetterLower(value[0]) &&
        value.All(character => char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character) || character == '_');

    private sealed record ResourceSchema(string[] Keys, string[] RequiredStrings, string[] RequiredIntegers, string[] OptionalStrings);
}
