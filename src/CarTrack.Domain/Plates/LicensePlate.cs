namespace CarTrack.Domain.Plates;

public sealed class LicensePlate
{
    private LicensePlate() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string CountryCode { get; private set; } = null!;
    public string DisplayValue { get; private set; } = null!;
    public string NormalizedValue { get; private set; } = null!;
    public string? CanonicalValue { get; private set; }

    public static LicensePlate Create(Guid userId, PlateNumber number)
    {
        ArgumentNullException.ThrowIfNull(number);
        if (userId == Guid.Empty)
            throw new ArgumentException("A license plate must have an owner.", nameof(userId));
        return new LicensePlate
        {
            Id = Guid.CreateVersion7(), UserId = userId, CountryCode = number.CountryCode,
            DisplayValue = number.DisplayValue, NormalizedValue = number.NormalizedValue, CanonicalValue = number.CanonicalValue,
        };
    }
}
