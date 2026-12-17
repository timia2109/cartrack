using System.Globalization;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace CarTrack.VehicleCatalog.Providers.MeterApp;

public static class MeterAppCsv
{
    // Enumerate the entire resource inside the import transaction to enforce the final row count.
    public static IEnumerable<string[]> ReadRows(Stream stream, MeterAppResource resource, CancellationToken cancellationToken)
    {
        foreach (var field in resource.Fields)
        {
            if (field.Type is not ("string" or "integer"))
                throw new InvalidDataException("Unsupported MeterApp CSV field type.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var parser = CreateParser(stream);
        var header = ReadFields(parser);
        if (header is null || !header.SequenceEqual(resource.Fields.Select(field => field.Name), StringComparer.Ordinal))
            throw new InvalidDataException("MeterApp CSV header does not match the manifest schema.");

        long count = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = ReadFields(parser);
            if (row is null)
                break;

            if (++count > resource.RowCount || row.Length != resource.Fields.Count)
                throw new InvalidDataException("MeterApp CSV row count or field count does not match the manifest.");

            for (var index = 0; index < row.Length; index++)
                ValidateField(row[index], resource.Fields[index]);

            yield return row;
        }

        if (count != resource.RowCount)
            throw new InvalidDataException("MeterApp CSV row count does not match the manifest.");
    }

    private static void ValidateField(string value, MeterAppField field)
    {
        if (field.Required && string.IsNullOrWhiteSpace(value))
            throw new InvalidDataException("MeterApp CSV is missing a required field value.");

        if (field.Type == "integer" && value.Length != 0 &&
            !long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
            throw new InvalidDataException("MeterApp CSV contains an invalid integer value.");
    }

    private static TextFieldParser CreateParser(Stream stream)
    {
        try
        {
            var parser = new TextFieldParser(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true,
                throwOnInvalidBytes: true), detectEncoding: false, leaveOpen: true)
            {
                TextFieldType = FieldType.Delimited,
                HasFieldsEnclosedInQuotes = true,
                TrimWhiteSpace = false,
            };
            parser.SetDelimiters(",");
            return parser;
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidDataException("Malformed MeterApp CSV content.", exception);
        }
    }

    private static string[]? ReadFields(TextFieldParser parser)
    {
        try
        {
            return parser.ReadFields();
        }
        catch (Exception exception) when (exception is MalformedLineException or DecoderFallbackException)
        {
            throw new InvalidDataException("Malformed MeterApp CSV content.", exception);
        }
    }
}
