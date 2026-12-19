using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using CarTrack.Application.Images;

namespace CarTrack.IntegrationTests;

internal sealed class WikimediaFixtureHandler(byte[] image) : HttpMessageHandler
{
    public List<Uri> Requests { get; } = [];
    public bool Unavailable { get; set; }
    public bool ChangeLicense { get; set; }
    public bool ChangeBytes { get; set; }
    private string Hash => Convert.ToHexStringLower(SHA1.HashData(image));

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri!;
        Requests.Add(url);
        if (Unavailable) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        if (url.Host == "www.wikidata.org")
        {
            if (url.Query.Contains("wbsearchentities"))
                return Json(new { search = new[] { new { id = "Q123" } } });
            return Json(new { entities = new Dictionary<string, object> { ["Q123"] = new { claims = new { P18 = new[] { new { mainsnak = new { datavalue = new { value = "Fictional.webp" } } } } } } } });
        }
        if (url.Host == "commons.wikimedia.org")
        {
            return Json(new { query = new { pages = new[]
            {
                Page("Fictional.webp", "https://upload.wikimedia.org/wikipedia/commons/a/ab/Fictional.webp?utm_source=commons.wikimedia.org&utm_campaign=imageinfo&utm_content=original",
                    ChangeLicense ? "CC BY 4.0" : "CC BY-SA 4.0", ChangeLicense ? "https://creativecommons.org/licenses/by/4.0/" : "https://creativecommons.org/licenses/by-sa/4.0/"),
                Page("Unlicensed.webp", "https://upload.wikimedia.org/wikipedia/commons/a/ab/Unlicensed.webp", "Unknown", "https://example.invalid/license"),
                Page("Unsafe.webp", "https://example.invalid/Unsafe.webp", "CC BY 4.0", "https://creativecommons.org/licenses/by/4.0/"),
                Page("UnexpectedQuery.webp", "https://upload.wikimedia.org/wikipedia/commons/a/ab/UnexpectedQuery.webp?redirect=example.invalid", "CC BY 4.0", "https://creativecommons.org/licenses/by/4.0/"),
            } } });
        }
        if (url.Host is "upload.wikimedia.org" or "thumb.wikimedia.org")
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(ChangeBytes && !url.AbsolutePath.Contains("/thumb/") ? [1, 2, 3] : image) });
        throw new InvalidOperationException("The image provider requested an unexpected host.");
    }

    private object Page(string filename, string source, string license, string licenseUrl) => new
    {
        title = "File:" + filename,
        imageinfo = new[]
        {
            new
            {
                mime = "image/webp", size = image.Length, width = 1200, height = 600, sha1 = Hash, url = source,
                descriptionurl = "https://commons.wikimedia.org/wiki/File:" + filename,
                thumburl = "https://thumb.wikimedia.org/wikipedia/commons/thumb/a/ab/" + filename + "/400px-" + filename + "?utm_source=commons.wikimedia.org&utm_campaign=imageinfo&utm_content=thumbnail",
                extmetadata = new Dictionary<string, object>
                {
                    ["Artist"] = new { value = "<a>Fictional artist</a>" },
                    ["Credit"] = new { value = "Own work" },
                    ["LicenseShortName"] = new { value = license },
                    ["LicenseUrl"] = new { value = licenseUrl },
                },
            },
        },
    };

    private static Task<HttpResponseMessage> Json(object value) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(value) });
}

internal sealed class FixtureImageProcessor : IVehicleImageProcessor
{
    public Task<ProcessedVehicleImage> ProcessAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken) =>
        Task.FromResult(new ProcessedVehicleImage(data.ToArray(), data.ToArray(), 1200, 600));
}
