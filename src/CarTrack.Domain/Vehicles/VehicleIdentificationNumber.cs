namespace CarTrack.Domain.Vehicles;

public sealed record VehicleIdentificationNumber
{
    private VehicleIdentificationNumber(string normalizedValue) => NormalizedValue = normalizedValue;

    public string NormalizedValue { get; }

    public bool HasModernFormat => NormalizedValue.Length == 17 && NormalizedValue.All(character =>
        char.IsAsciiDigit(character) || char.IsAsciiLetterUpper(character) && character is not ('I' or 'O' or 'Q'));

    public static VehicleIdentificationNumber? FromInput(string? input)
    {
        if (input is null)
            return null;

        var normalized = string.Concat(input.Where(character => !char.IsWhiteSpace(character))).ToUpperInvariant();
        return normalized.Length == 0 ? null : new VehicleIdentificationNumber(normalized);
    }
}
