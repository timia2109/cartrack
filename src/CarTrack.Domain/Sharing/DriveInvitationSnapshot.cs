namespace CarTrack.Domain.Sharing;

public sealed class DriveInvitationSnapshot
{
    private DriveInvitationSnapshot() { }
    public Guid InvitationId { get; private set; }
    public string SnapshotJson { get; private set; } = null!;
    public string PreviewJson { get; private set; } = null!;

    public static DriveInvitationSnapshot Create(Guid invitationId, string json, string previewJson) =>
        new() { InvitationId = invitationId, SnapshotJson = json, PreviewJson = previewJson };
}
