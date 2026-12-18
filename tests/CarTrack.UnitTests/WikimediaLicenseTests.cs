using CarTrack.VehicleImages;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class WikimediaLicenseTests
{
    [Theory]
    [InlineData("CC BY 4.0", "https://creativecommons.org/licenses/by/4.0/", true)]
    [InlineData("CC BY-SA 3.0", "http://creativecommons.org/licenses/by-sa/3.0", true)]
    [InlineData("CC0", "https://creativecommons.org/publicdomain/zero/1.0/", true)]
    [InlineData("CC BY 4.0", "https://creativecommons.org/licenses/by-sa/4.0/", false)]
    [InlineData("CC BY-NC 4.0", "https://creativecommons.org/licenses/by-nc/4.0/", false)]
    [InlineData("CC BY-ND 4.0", "https://creativecommons.org/licenses/by-nd/4.0/", false)]
    [InlineData("CC BY 3.0", "https://creativecommons.org/licenses/by/3.0/de/", false)]
    [InlineData("CC BY 4.0", "https://creativecommons.org.example.invalid/licenses/by/4.0/", false)]
    [InlineData("CC BY 4.0", "https://user@creativecommons.org/licenses/by/4.0/", false)]
    [InlineData("CC BY 4.0", "https://creativecommons.org:8443/licenses/by/4.0/", false)]
    [InlineData("CC BY 4.0", null, false)]
    public void LicensesMustMatchAnExplicitVerifiedCanonicalLicense(string name, string? url, bool accepted)
    {
        Assert.Equal(accepted, WikimediaLicense.TryNormalize(name, url, out var canonicalName, out var canonicalUrl));
        if (accepted)
        {
            Assert.NotEmpty(canonicalName);
            Assert.StartsWith("https://creativecommons.org/", canonicalUrl);
        }
    }
}
