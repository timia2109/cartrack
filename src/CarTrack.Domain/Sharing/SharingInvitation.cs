using CarTrack.Domain.History;
using CarTrack.Domain.Vehicles;

namespace CarTrack.Domain.Sharing;

public enum SharingInvitationKind { Ownership, Drive }
public enum SharingInvitationStatus { Pending, Accepted, Declined, Cancelled }

public sealed class SharingInvitation
{
    private SharingInvitation() { }

    public Guid Id { get; private set; }
    public Guid SenderId { get; private set; }
    public Guid RecipientId { get; private set; }
    public Guid VehicleId { get; private set; }
    public Guid PhysicalVehicleId { get; private set; }
    public Guid? DrivingEventId { get; private set; }
    public Guid? DrivingEventVersion { get; private set; }
    public Guid? RecipientVehicleId { get; private set; }
    public SharingInvitationKind Kind { get; private set; }
    public SharingInvitationStatus Status { get; private set; }
    public string ManufacturerName { get; private set; } = null!;
    public string ModelName { get; private set; } = null!;
    public int? DateYear { get; private set; }
    public int? DateMonth { get; private set; }
    public int? DateDay { get; private set; }
    public int? EndDateYear { get; private set; }
    public int? EndDateMonth { get; private set; }
    public int? EndDateDay { get; private set; }
    public decimal? DistanceKm { get; private set; }
    public DrivingUsageType? UsageType { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? RespondedAt { get; private set; }
    public HistoricalDate? Date => DateYear is { } year ? new HistoricalDate(year, DateMonth, DateDay) : null;
    public HistoricalDate? EndDate => EndDateYear is { } year ? new HistoricalDate(year, EndDateMonth, EndDateDay) : null;

    public static SharingInvitation Create(Vehicle vehicle, Guid recipientId, DateTimeOffset now, DrivingEvent? drive = null)
    {
        if (recipientId == Guid.Empty || recipientId == vehicle.UserId || vehicle.DeletedAt.HasValue)
            throw new ArgumentException("The invitation participants or vehicle are invalid.");
        if (drive is not null && (drive.VehicleId != vehicle.Id || drive.UserId != vehicle.UserId || drive.DeletedAt.HasValue))
            throw new ArgumentException("The drive must belong to the sender and vehicle.");
        return new SharingInvitation
        {
            Id = Guid.CreateVersion7(),
            SenderId = vehicle.UserId,
            RecipientId = recipientId,
            VehicleId = vehicle.Id,
            PhysicalVehicleId = vehicle.PhysicalVehicleId,
            DrivingEventId = drive?.Id,
            DrivingEventVersion = drive?.Version,
            Kind = drive is null ? SharingInvitationKind.Ownership : SharingInvitationKind.Drive,
            Status = SharingInvitationStatus.Pending,
            ManufacturerName = vehicle.ManufacturerName,
            ModelName = vehicle.ModelName,
            DateYear = drive?.DateYear,
            DateMonth = drive?.DateMonth,
            DateDay = drive?.DateDay,
            EndDateYear = drive?.EndDateYear,
            EndDateMonth = drive?.EndDateMonth,
            EndDateDay = drive?.EndDateDay,
            DistanceKm = drive?.Distance.Kilometers,
            UsageType = drive?.UsageType,
            CreatedAt = now.ToUniversalTime(),
        };
    }

    public void Respond(SharingInvitationStatus status, DateTimeOffset now, Guid? recipientVehicleId = null)
    {
        if (Status != SharingInvitationStatus.Pending || status == SharingInvitationStatus.Pending ||
            (status == SharingInvitationStatus.Accepted) != (recipientVehicleId is not null))
            throw new InvalidOperationException("The invitation response is invalid.");
        Status = status;
        RecipientVehicleId = recipientVehicleId;
        RespondedAt = now < CreatedAt ? CreatedAt : now.ToUniversalTime();
    }
}
