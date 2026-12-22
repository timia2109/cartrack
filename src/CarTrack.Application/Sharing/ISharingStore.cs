using CarTrack.Domain.History;
using CarTrack.Domain.Sharing;

namespace CarTrack.Application.Sharing;

public sealed record DirectoryUser(Guid Id, string? DisplayName, string? UserName);
public sealed record UserDirectoryResult(IReadOnlyList<DirectoryUser> Users);
public sealed record SharingInviteInput(Guid VehicleId, Guid RecipientId, Guid? DrivingEventId,
    bool ConfirmHistoricalProfile = false, IReadOnlyList<Guid>? ImageIds = null);
public sealed record SnapshotPlateSummary(string CountryCode, string DisplayValue);
public sealed record DriveSnapshotPreview(int? ModelYear, int? BuildYear, string? Color, string? Trim,
    decimal? PowerKw, decimal? DisplacementCc, IReadOnlyList<SnapshotPlateSummary> Plates, int ImageCount);
public sealed record SharingInvitationView(Guid Id, string Kind, string Status, string Direction, DirectoryUser OtherUser,
    string ManufacturerName, string ModelName, HistoricalDate? Date, HistoricalDate? EndDate, decimal? DistanceKm,
    string? UsageType, Guid? VehicleId, DateTimeOffset CreatedAt, DateTimeOffset? RespondedAt, DriveSnapshotPreview? DriveSnapshot);
public sealed record SharingInvitationPage(int Page, int Limit, int Total, IReadOnlyList<SharingInvitationView> Invitations);

public sealed class SharingConflictException(string code) : InvalidOperationException(code)
{
    public string Code { get; } = code;
}

public interface ISharingStore
{
    Task<UserDirectoryResult> SearchUsersAsync(Guid userId, string query, CancellationToken cancellationToken);
    Task<SharingInvitationPage> ListAsync(Guid userId, int page, int limit, CancellationToken cancellationToken);
    Task<Guid?> CreateAsync(Guid senderId, SharingInviteInput input, CancellationToken cancellationToken);
    Task<bool> RespondAsync(Guid userId, Guid invitationId, SharingInvitationStatus status, CancellationToken cancellationToken);
    Task<Guid?> AcceptAsync(Guid userId, Guid invitationId, ISharingAcceptance acceptance, CancellationToken cancellationToken);
}

// Acceptance runs inside the invitation store's transaction and with the physical vehicle locked.
public interface ISharingAcceptance
{
    Task<Guid> AcceptOwnershipAsync(SharingInvitation invitation, CancellationToken cancellationToken);
    Task<Guid> AcceptDriveAsync(SharingInvitation invitation, CancellationToken cancellationToken);
}
