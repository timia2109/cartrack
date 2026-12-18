using System.Security.Cryptography;
using System.Text;

namespace CarTrack.Application.RecycleBin;

internal static class RecyclePreview
{
    public static DeletionPreview Build(RecycleGraph graph, RecycleNode root, IReadOnlyList<RecycleNode> nodes)
    {
        var versionParts = nodes.OrderBy(node => node.Entry.Id).Select(node => $"{node.Entry.Id:D}/{node.Entry.Version:D}").ToList();
        var hasTechnical = root.Kind == RecycleKind.Vehicle && graph.TechnicalDetails is not null;
        if (hasTechnical)
            versionParts.Add($"technical/{graph.TechnicalDetails!.Version:D}");
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('|', versionParts)));
        return new DeletionPreview(graph.Vehicle.Id, root.Entry.Id, root.Kind, new Guid(hash.AsSpan(0, 16)), Count(nodes, hasTechnical));
    }

    public static RecycleCounts Count(IReadOnlyCollection<RecycleNode> nodes, bool hasTechnical) => new(
        nodes.Count(node => node.Kind == RecycleKind.Vehicle), nodes.Count(node => node.Kind == RecycleKind.DrivingEvent),
        nodes.Count(node => node.Kind == RecycleKind.OwnershipPeriod), nodes.Count(node => node.Kind == RecycleKind.OdometerReading),
        nodes.Count(node => node.Kind == RecycleKind.PlateAssignment), nodes.Count(node => node.Kind == RecycleKind.PlateObservation), hasTechnical ? 1 : 0);
}
