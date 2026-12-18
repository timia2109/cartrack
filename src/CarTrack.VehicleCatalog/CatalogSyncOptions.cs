using CarTrack.Application.Catalog;

namespace CarTrack.VehicleCatalog;

public sealed class CatalogSyncOptions
{
    public bool Enabled { get; set; } = true;
    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(24);
    public TimeSpan LockRetryDelay { get; set; } = TimeSpan.FromSeconds(60);
    public Dictionary<int, TimeSpan> RetryDelays { get; set; } = new()
    {
        [0] = TimeSpan.FromMinutes(15),
        [1] = TimeSpan.FromHours(1),
        [2] = TimeSpan.FromHours(6),
    };
    public decimal MaxRetirementPercent { get; set; } = CatalogRetirementGuard.DefaultLimitPercent;
    public string Repository { get; set; } = "MeterApp/vehicle-db";
    public string ProviderKey => Repository.ToLowerInvariant();
    public string? GitHubToken { get; set; }
    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(15);
    public TimeSpan MetadataTimeout { get; set; } = TimeSpan.FromSeconds(30);
    public TimeSpan DownloadTimeout { get; set; } = TimeSpan.FromMinutes(10);
    public TimeSpan ImportTimeout { get; set; } = TimeSpan.FromMinutes(30);
    public long MaxArchiveBytes { get; set; } = 500_000_000;
    public long MaxExtractedBytes { get; set; } = 2_000_000_000;

    public bool HasValidRetryDelays() => RetryDelays is { Count: 3 } && Enumerable.Range(0, 3)
        .All(index => RetryDelays.TryGetValue(index, out var delay) && delay > TimeSpan.Zero);

    public static bool IsValidRepository(string? repository)
    {
        if (repository is null)
            return false;

        var parts = repository.Split('/');
        return parts.Length == 2 && parts.All(part => !string.IsNullOrEmpty(part) && part is not ("." or "..") &&
            part.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.'));
    }
}
