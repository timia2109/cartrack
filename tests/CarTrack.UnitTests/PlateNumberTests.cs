using CarTrack.Domain.Plates;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class PlateNumberTests
{
    [Fact]
    public void CountryCodesAreTheDistinctIsoAlpha2Set()
    {
        Assert.Equal(249, CountryCodes.All.Count);
        Assert.Equal(249, CountryCodes.All.Distinct(StringComparer.Ordinal).Count());
        Assert.True(CountryCodes.IsValid("DE"));
        Assert.True(CountryCodes.IsValid("JP"));
        Assert.True(CountryCodes.IsValid("AQ"));
        Assert.False(CountryCodes.IsValid("ZZ"));
    }

    [Fact]
    public void GermanDistrictBoundaryDistinguishesOtherwiseIdenticalSearchValues()
    {
        var first = PlateNumber.FromInput("de", "AB-c 123");
        var second = PlateNumber.FromInput("DE", "A-BC 123");
        var ambiguous = PlateNumber.FromInput("DE", "ABC123");
        Assert.Equal("AB-c 123", first.DisplayValue);
        Assert.Equal("ABC123", first.NormalizedValue);
        Assert.Equal(first.NormalizedValue, second.NormalizedValue);
        Assert.Equal(first.NormalizedValue, ambiguous.NormalizedValue);
        Assert.Equal("AB|C|123", first.CanonicalValue);
        Assert.Equal("A|BC|123", second.CanonicalValue);
        Assert.Null(ambiguous.CanonicalValue);
    }

    [Theory]
    [InlineData("DE", "AB-C 0123")]
    [InlineData("DE", "AB-C 123H")]
    [InlineData("FR", "AB-C 123")]
    [InlineData("JP", "架空-123")]
    public void UnverifiedOrHistoricalFormatsRemainSearchableWithoutAutomaticIdentity(string country, string display)
    {
        var plate = PlateNumber.FromInput(country, display);
        Assert.Equal(display, plate.DisplayValue);
        Assert.Null(plate.CanonicalValue);
        Assert.NotEmpty(plate.NormalizedValue);
    }

    [Fact]
    public void RejectsOnlyInvalidCountryAndEmptyNumberInsteadOfAssumingModernFormat()
    {
        Assert.Throws<ArgumentException>(() => PlateNumber.FromInput("ZZ", "FIKTIV"));
        Assert.Throws<ArgumentException>(() => PlateNumber.FromInput("DE", " - "));
        Assert.Throws<ArgumentOutOfRangeException>(() => PlateNumber.FromInput("DE", new string('X', 129)));
        Assert.Null(PlateNumber.FromInput("DE", "FIKTIV").CanonicalValue);
    }
}
