using CarTrack.Domain.History;
using CarTrack.Domain.Vehicles;

namespace CarTrack.Application.History;

public sealed record CurrentPlateSummary(Guid Id, string CountryCode, string DisplayValue, bool IsPrimary, bool ConfirmedForToday);
public sealed record GarageVehicle(Vehicle Vehicle, IReadOnlyList<OwnershipPeriod> Periods, CurrentPlateSummary? Plate);
public sealed record GaragePage(IReadOnlyList<GarageVehicle> Vehicles, long Total);

public sealed record TimelineEntry
{
    public Guid Id { get; init; }
    public Guid VehicleId { get; init; }
    public string ManufacturerName { get; init; } = null!;
    public string ModelName { get; init; } = null!;
    public string? Nickname { get; init; }
    public bool IsDrivingEvent { get; init; }
    public int? StartYear { get; init; }
    public int? StartMonth { get; init; }
    public int? StartDay { get; init; }
    public int? EndYear { get; init; }
    public int? EndMonth { get; init; }
    public int? EndDay { get; init; }
    public int? AnchorYear { get; init; }
    public int? AnchorMonth { get; init; }
    public int? AnchorDay { get; init; }
    public decimal? StartOdometerKm { get; init; }
    public decimal? EndOdometerKm { get; init; }
    public decimal? ManualDistanceKm { get; init; }
    public string? UsageType { get; init; }
    public string? OtherDescription { get; init; }
    public string? OwnershipType { get; init; }
    public string? OwnershipStatus { get; init; }
    public Guid? TransitionFromPeriodId { get; init; }
    public DateOnly? TransitionOn { get; init; }
    public CurrentPlateSummary? Plate { get; init; }
}

public sealed record TimelinePage(IReadOnlyList<TimelineEntry> Entries, long Total);

public interface IHistoryOverviewStore
{
    Task<GaragePage> ReadGarageAsync(Guid userId, DateOnly today, bool? current, OwnershipType? type, int offset, int limit, CancellationToken cancellationToken);
    Task<TimelinePage> ReadTimelineAsync(Guid userId, DateOnly today, DrivingUsageType? usageType, bool? dated, int offset, int limit, CancellationToken cancellationToken);
}
