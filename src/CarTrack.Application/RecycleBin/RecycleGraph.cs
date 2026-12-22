using CarTrack.Domain.History;
using CarTrack.Domain.Images;
using CarTrack.Domain.Plates;
using CarTrack.Domain.Vehicles;

namespace CarTrack.Application.RecycleBin;

public enum RecycleKind { Vehicle, DrivingEvent, OwnershipPeriod, OdometerReading, PlateAssignment, PlateObservation, VehicleImage }
public sealed record RecycleNode(RecycleKind Kind, IRecyclableHistoryEntry Entry, Guid? ParentId, HistoricalDate? Date, Guid? PlateId = null);

public sealed record RecycleImageReference(Guid Id, Guid Version);

public sealed class RecycleGraph(Vehicle vehicle, VehicleTechnicalDetails? technicalDetails, IReadOnlyList<DrivingEvent> events,
    IReadOnlyList<OwnershipPeriod> periods, IReadOnlyList<OdometerReading> readings, IReadOnlyList<PlateAssignment> assignments,
    IReadOnlyList<PlateObservation> observations, IReadOnlyList<RecycleImageReference> images, IReadOnlyList<VehicleImage>? deletedImages = null)
{
    public Vehicle Vehicle { get; } = vehicle;
    public VehicleTechnicalDetails? TechnicalDetails { get; } = technicalDetails;
    public IReadOnlyList<DrivingEvent> Events { get; } = events;
    public IReadOnlyList<OwnershipPeriod> Periods { get; } = periods;
    public IReadOnlyList<OdometerReading> Readings { get; } = readings;
    public IReadOnlyList<PlateAssignment> Assignments { get; } = assignments;
    public IReadOnlyList<PlateObservation> Observations { get; } = observations;
    public IReadOnlyList<RecycleImageReference> Images { get; } = images;

    public IReadOnlyList<RecycleNode> Nodes { get; } = new[] { new RecycleNode(RecycleKind.Vehicle, vehicle, null, null) }
        .Concat(events.Select(entry => new RecycleNode(RecycleKind.DrivingEvent, entry, vehicle.Id, entry.Date)))
        .Concat(periods.Select(entry => new RecycleNode(RecycleKind.OwnershipPeriod, entry, vehicle.Id, entry.From ?? entry.Until)))
        .Concat(readings.Select(entry => new RecycleNode(RecycleKind.OdometerReading, entry, entry.OwnershipPeriodId, entry.Date)))
        .Concat(assignments.Select(entry => new RecycleNode(RecycleKind.PlateAssignment, entry, vehicle.Id, entry.ValidFrom, entry.LicensePlateId)))
        .Concat((deletedImages ?? []).Select(image => new RecycleNode(RecycleKind.VehicleImage, image, vehicle.Id, null)))
        .Concat(observations.Select(entry => new RecycleNode(RecycleKind.PlateObservation, entry, entry.DrivingEventId, null, entry.LicensePlateId)))
        .ToArray();

    public RecycleNode? Find(RecycleKind kind, Guid id) => Nodes.SingleOrDefault(node => node.Kind == kind && node.Entry.Id == id);

    public IReadOnlyList<RecycleNode> Tree(RecycleNode root)
    {
        var selected = new List<RecycleNode> { root };
        for (var index = 0; index < selected.Count; index++)
            selected.AddRange(Nodes.Where(node => node.ParentId == selected[index].Entry.Id));
        return selected;
    }

    public RecycleNode? DeletedParent(RecycleNode node)
    {
        if (node.ParentId is null)
            return null;
        if (Vehicle.DeletedAt.HasValue)
            return Find(RecycleKind.Vehicle, Vehicle.Id);
        var parent = Nodes.SingleOrDefault(candidate => candidate.Entry.Id == node.ParentId);
        return parent?.Entry.DeletedAt is not null ? parent : null;
    }
}
