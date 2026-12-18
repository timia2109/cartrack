using CarTrack.Domain.History;

namespace CarTrack.Application.History;

public sealed record OwnershipDetails(OwnershipPeriod Period, IReadOnlyList<OdometerReading> Readings);
public sealed record OwnershipPage(IReadOnlyList<OwnershipDetails> Periods, long Total);

public interface IOwnershipStore
{
    Task<OwnershipPage?> ReadActiveAsync(Guid userId, Guid vehicleId, int offset, int limit, CancellationToken cancellationToken);
    Task<OwnershipDetails?> ReadDetailAsync(Guid userId, Guid vehicleId, Guid periodId, CancellationToken cancellationToken);
    Task<IReadOnlyList<OwnershipPeriod>> LoadActiveAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken);
    Task<IReadOnlyList<OdometerReading>> LoadReadingsAsync(Guid userId, Guid periodId, CancellationToken cancellationToken);
    void Add(OwnershipPeriod period);
    void Add(OdometerReading reading);
    Task SaveAsync(CancellationToken cancellationToken);
}

public sealed class DuplicateOdometerEndpointException() : InvalidOperationException("An active endpoint reading already exists.");
