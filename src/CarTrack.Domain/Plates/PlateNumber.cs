using System.Text.RegularExpressions;

namespace CarTrack.Domain.Plates;

public sealed partial record PlateNumber
{
    private PlateNumber(string countryCode, string displayValue, string normalizedValue, string? canonicalValue)
    {
        CountryCode = countryCode;
        DisplayValue = displayValue;
        NormalizedValue = normalizedValue;
        CanonicalValue = canonicalValue;
    }

    public string CountryCode { get; }
    public string DisplayValue { get; }
    public string NormalizedValue { get; }
    public string? CanonicalValue { get; }

    public static PlateNumber FromInput(string countryCode, string displayValue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(countryCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayValue);
        if (displayValue.Length > 128)
            throw new ArgumentOutOfRangeException(nameof(displayValue), "A license plate must have at most 128 characters.");
        var country = countryCode.Trim().ToUpperInvariant();
        if (!CountryCodes.IsValid(country))
            throw new ArgumentException("Invalid ISO country code.", nameof(countryCode));
        var uppercase = displayValue.Trim().ToUpperInvariant();
        var search = string.Concat(uppercase.Where(character => !char.IsWhiteSpace(character) && character != '-'));
        ArgumentException.ThrowIfNullOrWhiteSpace(search, nameof(displayValue));

        // Separators can be removed for candidate search. Identity requires a verified, explicit structure.
        string? canonical = null;
        if (country == "DE")
        {
            var match = GermanStandardPlate().Match(uppercase);
            if (match.Success && search.Length <= 8)
                canonical = string.Join('|', match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value);
        }
        return new PlateNumber(country, displayValue, search, canonical);
    }

    // FZV § 9 and Anlage 1: district letters, distinct serial letter group and number. Unknown formats remain candidates.
    [GeneratedRegex(@"^([A-ZÄÖÜ]{1,3})[\s-]+([A-Z]{1,2})[\s-]*([1-9][0-9]{0,3})$", RegexOptions.CultureInvariant)]
    private static partial Regex GermanStandardPlate();
}
