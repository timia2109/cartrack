namespace CarTrack.Domain.History;

public interface IRecyclableHistoryEntry
{
    Guid Id { get; }
    Guid UserId { get; }
    Guid Version { get; }
    DateTimeOffset? DeletedAt { get; }
    Guid? DeletionOperationId { get; }
    void Delete(Guid operationId, DateTimeOffset now);
}
