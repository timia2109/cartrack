using System.Text;
using CarTrack.VehicleCatalog.Providers.MeterApp;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class MeterAppCsvTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private static readonly MeterAppField[] Fields =
    [
        new("model_id", "integer", true),
        new("model_name", "string", true),
        new("description", "string", false),
    ];

    [Fact]
    public void ReadsUnicodeQuotesMultilineFieldsAnd64BitIdentifiersWithoutTrimming()
    {
        const string csv = "model_id,model_name,description\r\n" +
            "5290000000,\" Fahrzeug, ÄÖ \" ,\"A \"\"quoted\"\" name\"\r\n" +
            "5290000001,Test,\"First line\nSecond line\"\r\n" +
            "5290000002,Another,\r\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var rows = MeterAppCsv.ReadRows(stream, Resource(3), CancellationToken).ToArray();

        Assert.Equal(3, rows.Length);
        Assert.Equal("5290000000", rows[0][0]);
        Assert.Equal(" Fahrzeug, ÄÖ ", rows[0][1]);
        Assert.Equal("A \"quoted\" name", rows[0][2]);
        Assert.Equal("First line\nSecond line", rows[1][2]);
        Assert.Equal(string.Empty, rows[2][2]);
    }

    [Fact]
    public void AcceptsUtf8BomAndMissingOptionalColumnWhenManifestAlsoOmitsIt()
    {
        var bytes = Encoding.UTF8.Preamble.ToArray().Concat("model_id,model_name\n1,Example\n"u8.ToArray()).ToArray();
        using var stream = new MemoryStream(bytes);
        var row = Assert.Single(MeterAppCsv.ReadRows(stream, Resource(1, Fields[..2]), CancellationToken));
        Assert.Equal(new[] { "1", "Example" }, row);
    }

    [Theory]
    [InlineData("model_id,incorrect_name,description\n1,Example,\n", 1)]
    [InlineData("model_id,model_name,description\n1,Example,\n", 2)]
    [InlineData("model_id,model_name,description\n1,Example,\n2,Other,\n", 1)]
    [InlineData("model_id,model_name,description\n1,Example\n", 1)]
    [InlineData("model_id,model_name,description\n,Example,\n", 1)]
    [InlineData("model_id,model_name,description\n1,   ,\n", 1)]
    [InlineData("model_id,model_name,description\n9223372036854775808,Example,\n", 1)]
    [InlineData("model_id,model_name,description\n1.5,Example,\n", 1)]
    [InlineData("model_id,model_name,description\n1,\"Unclosed,\n", 1)]
    public void RejectsMalformedContentAndManifestMismatches(string csv, int rows)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        Assert.Throws<InvalidDataException>(() => MeterAppCsv.ReadRows(stream, Resource(rows), CancellationToken).ToArray());
    }

    [Fact]
    public void RejectsInvalidUtf8()
    {
        var bytes = "model_id,model_name,description\n1,"u8.ToArray().Concat(new byte[] { 0xc3, 0x28 }).Concat(",\n"u8.ToArray()).ToArray();
        using var stream = new MemoryStream(bytes);
        Assert.Throws<InvalidDataException>(() => MeterAppCsv.ReadRows(stream, Resource(1), CancellationToken).ToArray());
    }

    [Fact]
    public void RejectsUnknownFieldType()
    {
        using var stream = new MemoryStream("model_id,model_name,description\n1,Example,\n"u8.ToArray());
        var fields = Fields.ToArray();
        fields[0] = fields[0] with { Type = "number" };
        Assert.Throws<InvalidDataException>(() => MeterAppCsv.ReadRows(stream, Resource(1, fields), CancellationToken).ToArray());
    }

    [Fact]
    public async Task RespectsCancellationBetweenRows()
    {
        using var stream = new MemoryStream("model_id,model_name,description\n1,Example,\n2,Second,\n"u8.ToArray());
        using var cancellation = new CancellationTokenSource();
        using var reader = MeterAppCsv.ReadRows(stream, Resource(2), cancellation.Token).GetEnumerator();
        Assert.True(reader.MoveNext());
        await cancellation.CancelAsync();
        Assert.ThrowsAny<OperationCanceledException>(() => reader.MoveNext());
    }

    private static MeterAppResource Resource(long rows, MeterAppField[]? fields = null) =>
        new("models", "csv/models.csv", rows, string.Empty, fields ?? Fields, ["model_id"]);
}
