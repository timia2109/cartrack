using CarTrack.Domain.Vehicles;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class VehicleIdentificationNumberTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\n\u00a0")]
    public void MissingInputRemainsUnknown(string? input) => Assert.Null(VehicleIdentificationNumber.FromInput(input));

    [Fact]
    public void NormalizesWhitespaceAndCaseBeforeCheckingTheFormat()
    {
        var number = VehicleIdentificationNumber.FromInput(" zz zz\tzzzz\u00a0zzzzzzzzz ");
        Assert.NotNull(number);
        Assert.Equal("ZZZZZZZZZZZZZZZZZ", number.NormalizedValue);
        Assert.True(number.HasModernFormat);
        Assert.Equal(number, VehicleIdentificationNumber.FromInput("ZZZZZZZZZZZZZZZZZ"));
    }

    [Theory]
    [InlineData("ZZZZZZZZZZZZZZZZI")]
    [InlineData("ZZZZZZZZZZZZZZZZO")]
    [InlineData("ZZZZZZZZZZZZZZZZQ")]
    [InlineData("ZZZZZZZZZZZZZZZZÄ")]
    [InlineData("OLD-12")]
    [InlineData("ZZZZZZZZZZZZZZZZ")]
    [InlineData("ZZZZZZZZZZZZZZZZZZ")]
    public void PreservesHistoricalAndOtherNonModernInputsForAFormatWarning(string input)
    {
        var number = VehicleIdentificationNumber.FromInput(input.ToLowerInvariant());
        Assert.NotNull(number);
        Assert.Equal(input, number.NormalizedValue);
        Assert.False(number.HasModernFormat);
    }

    [Fact]
    public void ModernFormatAcceptsOnlyTheAllowedAsciiLettersAndDigits()
    {
        var number = VehicleIdentificationNumber.FromInput("ZZZZZ0123456789ZZ");
        Assert.NotNull(number);
        Assert.True(number.HasModernFormat);
    }
}
