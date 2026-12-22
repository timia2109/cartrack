using CarTrack.Domain.History;
using CarTrack.Application.Sharing;

namespace CarTrack.Application.History;

public sealed record DrivingEventPage(IReadOnlyList<DrivingEvent> Events, long Total, IReadOnlyDictionary<Guid, DirectoryUser> Drivers);

public interface IDrivingEventStore
{
    Task<DrivingEventPage?> ReadActiveAsync(Guid userId, Guid vehicleId, int offset, int limit, CancellationToken cancellationToken);
    Task<DrivingEvent?> FindActiveAsync(Guid userId, Guid vehicleId, Guid eventId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DrivingEvent>> ReadOtherDatedEventsAsync(Guid userId, Guid vehicleId, Guid? excludedId, CancellationToken cancellationToken);
    void Add(DrivingEvent entry);
    Task SaveAsync(CancellationToken cancellationToken);
}

public sealed class HistoryVersionConflictException() : InvalidOperationException("The history entry changed concurrently.");

public sealed class DrivingOverlapConfirmationRequiredException(IReadOnlyList<Guid> conflictingEventIds)
    : InvalidOperationException("Overlapping driving events require confirmation.")
{
    public IReadOnlyList<Guid> ConflictingEventIds { get; } = conflictingEventIds;
}

public sealed class HistoryValidationException(string code) : ArgumentException("The history entry is invalid.")
{
    public string Code { get; } = code;
}
