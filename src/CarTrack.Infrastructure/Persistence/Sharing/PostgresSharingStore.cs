using CarTrack.Application.History;
using CarTrack.Application.Sharing;
using CarTrack.Domain.Sharing;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Sharing;

internal sealed class PostgresSharingStore(CarTrackDbContext db, IVehicleHistoryLock historyLock,
    HistoryCalendar calendar, TimeProvider clock) : ISharingStore
{
    public async Task<UserDirectoryResult> SearchUsersAsync(Guid userId, string query, CancellationToken cancellationToken)
    {
        var pattern = "%" + query.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        var users = await db.Users.AsNoTracking().Where(user => user.Id != userId &&
            (user.DisplayName != null && EF.Functions.ILike(user.DisplayName, pattern, "\\") ||
             user.UserName != null && EF.Functions.ILike(user.UserName, pattern, "\\")))
            .OrderBy(user => user.DisplayName).ThenBy(user => user.UserName).ThenBy(user => user.Id)
            .Select(user => new DirectoryUser(user.Id, user.DisplayName, user.UserName)).Take(20).ToListAsync(cancellationToken);
        return new UserDirectoryResult(users);
    }

    public async Task<SharingInvitationPage> ListAsync(Guid userId, int page, int limit, CancellationToken cancellationToken)
    {
        var personal = db.SharingInvitations.AsNoTracking().Where(invite => invite.SenderId == userId || invite.RecipientId == userId);
        var total = await personal.CountAsync(cancellationToken);
        var items = await (from invite in personal
            join other in db.Users.AsNoTracking() on (invite.SenderId == userId ? invite.RecipientId : invite.SenderId) equals other.Id
            orderby invite.CreatedAt descending, invite.Id descending
            select new { invite, other.Id, other.DisplayName, other.UserName, Preview = db.DriveInvitationSnapshots
                .Where(row => row.InvitationId == invite.Id).Select(row => row.PreviewJson).SingleOrDefault() })
            .Skip((page - 1) * limit).Take(limit).ToListAsync(cancellationToken);
        var result = items.Select(item =>
        {
            var invite = item.invite;
            var outgoing = invite.SenderId == userId;
            return new SharingInvitationView(invite.Id, invite.Kind.ToString(), invite.Status.ToString(),
                outgoing ? "Outgoing" : "Incoming", new DirectoryUser(item.Id, item.DisplayName, item.UserName),
                invite.ManufacturerName, invite.ModelName, invite.Date, invite.EndDate, invite.DistanceKm, invite.UsageType?.ToString(),
                outgoing ? invite.VehicleId : invite.RecipientVehicleId, invite.CreatedAt, invite.RespondedAt,
                item.Preview is null ? null : JsonSerializer.Deserialize<DriveSnapshotPreview>(item.Preview));
        }).ToArray();
        return new SharingInvitationPage(page, limit, total, result);
    }

    public async Task<Guid?> CreateAsync(Guid senderId, SharingInviteInput input, CancellationToken cancellationToken)
    {
        await using var transaction = await historyLock.TryLockAsync(senderId, input.VehicleId, cancellationToken);
        if (transaction is null || input.RecipientId == senderId ||
            !await db.Users.AnyAsync(user => user.Id == input.RecipientId &&
                (user.DisplayName != null || user.UserName != null), cancellationToken))
            return null;
        var vehicle = transaction.Vehicle;
        var drive = input.DrivingEventId.HasValue ? await db.DrivingEvents.AsNoTracking().SingleOrDefaultAsync(entry =>
            entry.Id == input.DrivingEventId && entry.UserId == senderId && entry.VehicleId == vehicle.Id && entry.DeletedAt == null,
            cancellationToken) : null;
        if (input.DrivingEventId.HasValue && drive is null)
            return null;
        if (drive is null && (vehicle.IsHistoricalSnapshot || !await IsCurrentOwnerAsync(senderId, vehicle.Id, cancellationToken)))
            return null;
        if (drive is null && await db.Vehicles.AnyAsync(personal => personal.PhysicalVehicleId == vehicle.PhysicalVehicleId &&
                personal.UserId == input.RecipientId && personal.DeletedAt == null, cancellationToken))
            throw new SharingConflictException("sharing_already_linked");
        var pending = db.SharingInvitations.Where(invite => invite.Status == SharingInvitationStatus.Pending);
        var duplicate = drive is null
            ? await pending.SingleOrDefaultAsync(invite => invite.Kind == SharingInvitationKind.Ownership &&
                invite.PhysicalVehicleId == vehicle.PhysicalVehicleId && invite.RecipientId == input.RecipientId, cancellationToken)
            : await pending.SingleOrDefaultAsync(invite => invite.Kind == SharingInvitationKind.Drive && invite.DrivingEventId == drive.Id, cancellationToken);
        if (duplicate is not null)
        {
            if (duplicate.SenderId != senderId || duplicate.RecipientId != input.RecipientId)
                throw new SharingConflictException("sharing_invitation_exists");
            return duplicate.Id;
        }
        var invitation = SharingInvitation.Create(vehicle, input.RecipientId, clock.GetUtcNow(), drive);
        db.SharingInvitations.Add(invitation);
        if (drive is not null)
            db.DriveInvitationSnapshots.Add(await DriveSnapshotCapture.CaptureAsync(db, invitation, vehicle, drive, input, cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return invitation.Id;
    }

    public async Task<bool> RespondAsync(Guid userId, Guid invitationId, SharingInvitationStatus status, CancellationToken cancellationToken)
    {
        if (status is not (SharingInvitationStatus.Declined or SharingInvitationStatus.Cancelled))
            throw new ArgumentOutOfRangeException(nameof(status));
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var invite = await db.SharingInvitations.FromSqlInterpolated($"""
            SELECT * FROM public."SharingInvitations" WHERE "Id" = {invitationId}
                AND (({status == SharingInvitationStatus.Cancelled} AND "SenderId" = {userId}) OR
                     ({status == SharingInvitationStatus.Declined} AND "RecipientId" = {userId}))
            FOR UPDATE
            """).SingleOrDefaultAsync(cancellationToken);
        if (invite is null)
            return false;
        if (invite.Status == status)
            return true;
        if (invite.Status != SharingInvitationStatus.Pending)
            throw new SharingConflictException("sharing_invitation_resolved");
        invite.Respond(status, clock.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await db.DriveInvitationSnapshots.Where(row => row.InvitationId == invite.Id).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<Guid?> AcceptAsync(Guid userId, Guid invitationId, ISharingAcceptance acceptance, CancellationToken cancellationToken)
    {
        var initial = await db.SharingInvitations.AsNoTracking().SingleOrDefaultAsync(invite => invite.Id == invitationId &&
            invite.RecipientId == userId, cancellationToken);
        if (initial is null)
            return null;
        if (initial.Status == SharingInvitationStatus.Accepted)
            return initial.RecipientVehicleId;
        if (initial.Status != SharingInvitationStatus.Pending)
            throw new SharingConflictException("sharing_invitation_resolved");
        await using var transaction = await historyLock.TryLockAsync(initial.SenderId, initial.VehicleId, cancellationToken);
        if (transaction is null)
            throw new SharingConflictException("sharing_source_changed");
        var invite = await db.SharingInvitations.FromSqlInterpolated($"""
            SELECT * FROM public."SharingInvitations" WHERE "Id" = {invitationId} AND "RecipientId" = {userId} FOR UPDATE
            """).SingleAsync(cancellationToken);
        if (invite.Status == SharingInvitationStatus.Accepted)
            return invite.RecipientVehicleId;
        if (invite.Status != SharingInvitationStatus.Pending)
            throw new SharingConflictException("sharing_invitation_resolved");
        if (transaction.Vehicle.PhysicalVehicleId != invite.PhysicalVehicleId)
            throw new SharingConflictException("sharing_source_changed");
        if (invite.Kind == SharingInvitationKind.Ownership && !await IsCurrentOwnerAsync(invite.SenderId, invite.VehicleId, cancellationToken) ||
            invite.Kind == SharingInvitationKind.Drive && !await db.DrivingEvents.AnyAsync(drive =>
                drive.Id == invite.DrivingEventId && drive.UserId == invite.SenderId && drive.VehicleId == invite.VehicleId &&
                drive.Version == invite.DrivingEventVersion && drive.DeletedAt == null, cancellationToken))
            throw new SharingConflictException("sharing_source_changed");
        var vehicleId = invite.Kind == SharingInvitationKind.Ownership
            ? await acceptance.AcceptOwnershipAsync(invite, cancellationToken)
            : await acceptance.AcceptDriveAsync(invite, cancellationToken);
        invite.Respond(SharingInvitationStatus.Accepted, clock.GetUtcNow(), vehicleId);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return vehicleId;
    }

    private async Task<bool> IsCurrentOwnerAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken)
    {
        var periods = await db.OwnershipPeriods.AsNoTracking().Where(period => period.UserId == userId &&
            period.VehicleId == vehicleId && period.DeletedAt == null).ToListAsync(cancellationToken);
        return periods.Any(period => period.IsCurrentOn(calendar.Today));
    }
}
