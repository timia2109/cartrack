using System.Security.Cryptography;
using System.Text;
using CarTrack.Application.History;
using CarTrack.Application.Plates;
using CarTrack.Domain.History;

namespace CarTrack.Application.RecycleBin;

public sealed record RecycleCounts(int Vehicles, int DrivingEvents, int OwnershipPeriods, int OdometerReadings,
    int PlateAssignments, int PlateObservations, int TechnicalProfiles);
public sealed record DeletionPreview(Guid VehicleId, Guid Id, RecycleKind Kind, Guid Version, RecycleCounts Counts);
public sealed record RecycleBinEntry(Guid VehicleId, Guid Id, RecycleKind Kind, Guid Version, Guid OperationId, DateTimeOffset DeletedAt,
    DateTimeOffset ExpiresAt, string ManufacturerName, string ModelName, string? Nickname, HistoricalDate? Date,
    RecycleKind? BlockedByKind, Guid? BlockedById, RecycleCounts Counts);
public sealed record RecycleBinPage(IReadOnlyList<RecycleBinEntry> Entries, long Total);
public sealed record RecycleBinPolicy(int RetentionDays);

public sealed class RecycleBinService(IRecycleBinStore store, IVehicleHistoryLock historyLock, IPlateStore plates,
    RecycleBinPolicy policy, TimeProvider timeProvider)
{
    public async Task<DeletionPreview?> PreviewAsync(Guid userId, Guid vehicleId, RecycleKind kind, Guid id, CancellationToken cancellationToken)
    {
        var graph = await store.ReadGraphAsync(userId, vehicleId, false, cancellationToken);
        var root = graph?.Find(kind, id);
        if (graph is null || root is null || root.Entry.DeletedAt.HasValue || graph.DeletedParent(root) is not null)
            return null;
        return BuildPreview(graph, root);
    }

    public async Task<bool> DeleteAsync(Guid userId, Guid vehicleId, RecycleKind kind, Guid id, Guid previewVersion, CancellationToken cancellationToken, Guid? parentId = null)
    {
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null)
            return false;
        var initial = await store.ReadGraphAsync(userId, vehicleId, false, cancellationToken);
        var initialRoot = initial?.Find(kind, id);
        if (initial is null || initialRoot is null || initialRoot.Entry.DeletedAt.HasValue || initial.DeletedParent(initialRoot) is not null || parentId.HasValue && initialRoot.ParentId != parentId)
            return false;
        var plateIds = ActiveTree(initial, initialRoot).Where(node => node.PlateId.HasValue).Select(node => node.PlateId!.Value).Distinct().ToArray();
        if (!await plates.LockPlatesAsync(userId, plateIds, cancellationToken))
            throw new RecycleVersionConflictException();
        var graph = await store.ReadGraphAsync(userId, vehicleId, true, cancellationToken);
        var root = graph?.Find(kind, id);
        if (graph is null || root is null || root.Entry.DeletedAt.HasValue || graph.DeletedParent(root) is not null || parentId.HasValue && root.ParentId != parentId)
            return false;
        if (BuildPreview(graph, root).Version != previewVersion)
            throw new RecycleVersionConflictException();
        var operation = Guid.CreateVersion7();
        var now = timeProvider.GetUtcNow();
        foreach (var node in ActiveTree(graph, root))
            node.Entry.Delete(operation, now);
        await store.SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<RecycleBinPage> ReadAsync(Guid userId, int offset, int limit, CancellationToken cancellationToken)
    {
        var graphs = await store.ReadDeletedGraphsAsync(userId, cancellationToken);
        var entries = graphs.SelectMany(graph => graph.Nodes.Where(node => node.Entry.DeletedAt.HasValue)
            .Where(node => !graph.Nodes.Any(parent => parent.Entry.Id == node.ParentId && parent.Entry.DeletionOperationId == node.Entry.DeletionOperationId))
            .Select(node =>
            {
                var blocked = graph.DeletedParent(node);
                var selected = graph.Tree(node).Where(child => child.Entry.DeletionOperationId == node.Entry.DeletionOperationId).ToArray();
                return new RecycleBinEntry(graph.Vehicle.Id, node.Entry.Id, node.Kind, node.Entry.Version, node.Entry.DeletionOperationId!.Value,
                    node.Entry.DeletedAt!.Value, node.Entry.DeletedAt.Value.AddDays(policy.RetentionDays), graph.Vehicle.ManufacturerName,
                    graph.Vehicle.ModelName, graph.Vehicle.Nickname, node.Date, blocked?.Kind, blocked?.Entry.Id,
                    Count(selected, node.Kind == RecycleKind.Vehicle && graph.TechnicalDetails is not null));
            })).OrderByDescending(entry => entry.DeletedAt).ThenByDescending(entry => entry.Id).ToArray();
        return new RecycleBinPage(entries.Skip(offset).Take(limit).ToArray(), entries.Length);
    }

    private static IReadOnlyList<RecycleNode> ActiveTree(RecycleGraph graph, RecycleNode root) => graph.Tree(root)
        .Where(node => node.Entry.DeletedAt is null).ToArray();

    private static DeletionPreview BuildPreview(RecycleGraph graph, RecycleNode root)
    {
        var nodes = ActiveTree(graph, root);
        var versionParts = nodes.OrderBy(node => node.Entry.Id).Select(node => $"{node.Entry.Id:D}/{node.Entry.Version:D}").ToList();
        var hasTechnical = root.Kind == RecycleKind.Vehicle && graph.TechnicalDetails is not null;
        if (hasTechnical)
            versionParts.Add($"technical/{graph.TechnicalDetails!.Version:D}");
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('|', versionParts)));
        return new DeletionPreview(graph.Vehicle.Id, root.Entry.Id, root.Kind, new Guid(hash.AsSpan(0, 16)), Count(nodes, hasTechnical));
    }

    private static RecycleCounts Count(IReadOnlyCollection<RecycleNode> nodes, bool hasTechnical) => new(
        nodes.Count(node => node.Kind == RecycleKind.Vehicle), nodes.Count(node => node.Kind == RecycleKind.DrivingEvent),
        nodes.Count(node => node.Kind == RecycleKind.OwnershipPeriod), nodes.Count(node => node.Kind == RecycleKind.OdometerReading),
        nodes.Count(node => node.Kind == RecycleKind.PlateAssignment), nodes.Count(node => node.Kind == RecycleKind.PlateObservation), hasTechnical ? 1 : 0);
}
