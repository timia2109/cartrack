using CarTrack.Application.History;
using CarTrack.Application.Sharing;
using CarTrack.Domain.History;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Sharing;

internal sealed class PostgresSharedVehicleOwners(CarTrackDbContext db, IVehicleHistoryLock historyLock, HistoryCalendar calendar, TimeProvider clock) : ISharedVehicleOwners
{
    public async Task<SharedVehicleOwners?> ReadAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken)
    {
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null) return null;
        var reference = transaction.Vehicle;
        if (reference.IsHistoricalSnapshot)
        {
            await transaction.CommitAsync(cancellationToken);
            return new SharedVehicleOwners([], false);
        }
        var members = await db.Vehicles.AsNoTracking().Where(row => row.PhysicalVehicleId == reference.PhysicalVehicleId && row.DeletedAt == null)
            .ToArrayAsync(cancellationToken);
        var ids = members.Select(row => row.Id).ToArray();
        var periods = await db.OwnershipPeriods.AsNoTracking().Where(row => ids.Contains(row.VehicleId) && row.DeletedAt == null).ToArrayAsync(cancellationToken);
        var today = calendar.Today;
        var owners = periods.Where(row => row.IsCurrentOn(today)).Select(row => row.UserId).Distinct().ToArray();
        if (!owners.Contains(userId))
        {
            await transaction.CommitAsync(cancellationToken);
            return new SharedVehicleOwners([], false);
        }
        var users = await db.Users.AsNoTracking().Where(row => owners.Contains(row.Id)).OrderBy(row => row.DisplayName).ThenBy(row => row.Id)
            .Select(row => new DirectoryUser(row.Id, row.DisplayName, row.UserName)).ToArrayAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new SharedVehicleOwners(users, true);
    }

    public async Task<bool> EndAsync(Guid userId, Guid vehicleId, HistoricalDate date, CancellationToken cancellationToken, bool? confirmHistoricalProfile = null, IReadOnlyList<Guid>? imageIds = null)
    {
        if (date.Precision != HistoricalDatePrecision.Day)
            throw new SharingConflictException("shared_ownership_end_requires_exact_day");
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null) return false;
        var periods = await db.OwnershipPeriods.Where(row => row.UserId == userId && row.VehicleId == vehicleId && row.DeletedAt == null)
            .ToArrayAsync(cancellationToken);
        var current = periods.SingleOrDefault(period => period.IsCurrentOn(calendar.Today));
        if (current is null) return false;
        var retrospective = date.Earliest < calendar.Today;
        HistoricalOwnershipDeparture? departure = null;
        if (retrospective)
        {
            var vehicle = transaction.Vehicle;
            if (!await db.Vehicles.AnyAsync(row => row.PhysicalVehicleId == vehicle.PhysicalVehicleId && row.Id != vehicle.Id && row.DeletedAt == null, cancellationToken))
                throw new SharingConflictException("shared_ownership_end_requires_current_or_future_day");
            if (confirmHistoricalProfile is null)
                throw new SharingConflictException("shared_ownership_historical_confirmation_required");
            var selected = imageIds?.Distinct().ToArray() ?? [];
            if (selected.Contains(Guid.Empty) || selected.Length > 1000 || !confirmHistoricalProfile.Value && selected.Length != 0 ||
                await db.VehicleImages.CountAsync(row => row.VehicleId == vehicle.Id && row.UserId == userId && row.DeletedAt == null && selected.Contains(row.Id), cancellationToken) != selected.Length)
                throw new SharingConflictException("invalid_historical_image_selection");
            departure = new HistoricalOwnershipDeparture(date.Earliest, confirmHistoricalProfile.Value, selected);
        }
        var profile = current.GetProfile() with { Until = date, Status = date.Earliest <= calendar.Today ? OwnershipStatus.Ended : OwnershipStatus.Current };
        var plan = OwnershipRules.Evaluate(current, profile, periods, calendar.Today, null, null);
        var now = clock.GetUtcNow();
        current.Change(plan.Profile, now, plan.Transition);
        foreach (var other in plan.OtherChanges) other.Period.Change(other.Profile, now, other.Transition);
        if (departure is null)
            await db.SaveChangesAsync(cancellationToken);
        else
        {
            // Ownership periods are private. End the period and detach the selected historical resources in the same physical transaction.
            await db.SaveWithoutReplicationAsync(cancellationToken);
            await SharedMembershipLifecycle.DetachAsync(db, transaction.Vehicle, now, calendar, cancellationToken, departure);
        }
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
