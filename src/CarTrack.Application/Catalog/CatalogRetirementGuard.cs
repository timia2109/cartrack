namespace CarTrack.Application.Catalog;

public enum CatalogRetirementGroup
{
    Manufacturers,
    Models,
    ModelYears,
}

public readonly record struct CatalogRetirementCount(long PreviouslyActive, long Missing);

public sealed record CatalogRetirementCounts(CatalogRetirementCount Manufacturers, CatalogRetirementCount Models,
    CatalogRetirementCount ModelYears);

public sealed record CatalogRetirementViolation(CatalogRetirementGroup Group, CatalogRetirementCount Count);

public sealed class CatalogRetirementLimitExceededException(
    IReadOnlyList<CatalogRetirementViolation> violations, decimal limitPercent)
    : Exception("Catalog retirement limit exceeded.")
{
    public IReadOnlyList<CatalogRetirementViolation> Violations { get; } = violations;
    public decimal LimitPercent { get; } = limitPercent;
}

public static class CatalogRetirementGuard
{
    public const decimal DefaultLimitPercent = 10;

    public static void EnsureAllowed(CatalogRetirementCounts counts, decimal limitPercent = DefaultLimitPercent)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limitPercent, 0m);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limitPercent, 100m);

        var violations = new List<CatalogRetirementViolation>();
        Check(CatalogRetirementGroup.Manufacturers, counts.Manufacturers, limitPercent, violations);
        Check(CatalogRetirementGroup.Models, counts.Models, limitPercent, violations);
        Check(CatalogRetirementGroup.ModelYears, counts.ModelYears, limitPercent, violations);

        if (violations.Count > 0)
            throw new CatalogRetirementLimitExceededException(violations.AsReadOnly(), limitPercent);
    }

    private static void Check(CatalogRetirementGroup group, CatalogRetirementCount counts, decimal limitPercent,
        List<CatalogRetirementViolation> violations)
    {
        if (counts.PreviouslyActive < 0 || counts.Missing < 0 || counts.Missing > counts.PreviouslyActive)
            throw new ArgumentOutOfRangeException(nameof(counts), "Missing catalog entries must be within the previously active count.");

        // Compare without rounding the percentage. An empty previous group has no comparison basis.
        if (counts.Missing * 100m > counts.PreviouslyActive * limitPercent)
            violations.Add(new CatalogRetirementViolation(group, counts));
    }
}
