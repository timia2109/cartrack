namespace CarTrack.Application.RecycleBin;

public sealed record ExpiredRecycleEntry
{
    public Guid UserId { get; init; }
    public Guid VehicleId { get; init; }
    public RecycleKind Kind { get; init; }
    public Guid Id { get; init; }
    public Guid Version { get; init; }
    public DateTimeOffset DeletedAt { get; init; }
}

public interface IRecyclePurgeStore
{
    Task<IReadOnlyList<ExpiredRecycleEntry>> ReadExpiredAsync(DateTimeOffset cutoff, int limit, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> ReadReferencingPlateIdsAsync(Guid userId, Guid[] assignmentIds, CancellationToken cancellationToken);
    Task RemoveAsync(Guid userId, RecycleNode root, IReadOnlyList<RecycleNode> nodes, DateTimeOffset now, CancellationToken cancellationToken);
}
