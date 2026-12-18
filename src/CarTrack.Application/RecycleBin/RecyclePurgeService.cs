using CarTrack.Application.History;
using CarTrack.Application.Plates;

namespace CarTrack.Application.RecycleBin;

public sealed class RecyclePurgeService(IRecycleBinStore store, IRecyclePurgeStore purge, IVehicleHistoryLock historyLock,
    IPlateStore plates, TimeProvider timeProvider)
{
    public async Task<DeletionPreview?> PreviewAsync(Guid userId, Guid vehicleId, RecycleKind kind, Guid id, CancellationToken cancellationToken)
    {
        var graph = await store.ReadGraphAsync(userId, vehicleId, false, cancellationToken);
        var root = graph?.Find(kind, id);
        if (graph is null || root is null || !CanPurge(graph, root))
            return null;
        return RecyclePreview.Build(graph, root, graph.Tree(root));
    }

    public Task<bool> PurgeAsync(Guid userId, Guid vehicleId, RecycleKind kind, Guid id, Guid previewVersion, CancellationToken cancellationToken) =>
        PurgeCoreAsync(userId, vehicleId, kind, id, previewVersion, null, cancellationToken);

    public Task<bool> PurgeExpiredAsync(ExpiredRecycleEntry entry, DateTimeOffset cutoff, CancellationToken cancellationToken) =>
        PurgeCoreAsync(entry.UserId, entry.VehicleId, entry.Kind, entry.Id, entry.Version, cutoff, cancellationToken);

    private async Task<bool> PurgeCoreAsync(Guid userId, Guid vehicleId, RecycleKind kind, Guid id, Guid version, DateTimeOffset? cutoff,
        CancellationToken cancellationToken)
    {
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken, includeDeleted: true);
        if (transaction is null)
            return false;
        var initial = await store.ReadGraphAsync(userId, vehicleId, false, cancellationToken);
        var initialRoot = initial?.Find(kind, id);
        if (initial is null || initialRoot is null || !CanPurge(initial, initialRoot))
            return false;
        if (cutoff.HasValue && initialRoot.Entry.DeletedAt > cutoff)
            return false;
        var initialNodes = initial.Tree(initialRoot);
        var assignmentIds = initialNodes.Where(node => node.Kind == RecycleKind.PlateAssignment).Select(node => node.Entry.Id).ToArray();
        var referencingPlateIds = await purge.ReadReferencingPlateIdsAsync(userId, assignmentIds, cancellationToken);
        var plateIds = initialNodes.Where(node => node.PlateId.HasValue).Select(node => node.PlateId!.Value).Concat(referencingPlateIds).Distinct().ToArray();
        if (!await plates.LockPlatesAsync(userId, plateIds, cancellationToken))
            throw new RecycleVersionConflictException();
        var graph = await store.ReadGraphAsync(userId, vehicleId, true, cancellationToken);
        var root = graph?.Find(kind, id);
        if (graph is null || root is null || !CanPurge(graph, root))
            return false;
        var nodes = graph.Tree(root);
        if (cutoff.HasValue)
        {
            if (root.Entry.DeletedAt > cutoff || root.Entry.Version != version)
                return false;
        }
        else if (RecyclePreview.Build(graph, root, nodes).Version != version)
            throw new RecycleVersionConflictException();
        await purge.RemoveAsync(userId, root, nodes, timeProvider.GetUtcNow(), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static bool CanPurge(RecycleGraph graph, RecycleNode root) => root.Entry.DeletedAt.HasValue &&
        graph.Tree(root).All(node => node.Entry.DeletedAt.HasValue) &&
        !graph.Nodes.Any(parent => parent.Entry.Id == root.ParentId && parent.Entry.DeletionOperationId == root.Entry.DeletionOperationId);
}
