using System.Data;
using CarTrack.Application.Vehicles;
using CarTrack.Domain.Vehicles;
using CarTrack.Infrastructure.Persistence.History;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Vehicles;

internal sealed class PostgresPrivateVehicleSearch(CarTrackDbContext db) : IPrivateVehicleSearch
{
    public async Task<PrivateVehicleSearchPage> SearchAsync(Guid userId, string text, DateOnly today, int page, int limit,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var vehicles = db.Vehicles.AsNoTracking().Where(vehicle => vehicle.UserId == userId && vehicle.DeletedAt == null);
        var tokens = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var names = vehicles;
        foreach (var token in tokens.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var pattern = $"%{EscapeLike(token)}%";
            names = names.Where(vehicle => EF.Functions.ILike(vehicle.ManufacturerName, pattern, "\\") ||
                EF.Functions.ILike(vehicle.ModelName, pattern, "\\") || EF.Functions.ILike(vehicle.Nickname!, pattern, "\\"));
        }
        var vin = VehicleIdentificationNumber.FromInput(text)?.NormalizedValue;
        var plateKey = string.Concat(text.ToUpperInvariant().Where(character => !char.IsWhiteSpace(character) && character != '-'));
        var platePattern = $"%{EscapeLike(plateKey)}%";
        var vinPattern = $"%{EscapeLike(vin ?? string.Empty)}%";
        var plates = db.LicensePlates.AsNoTracking().Where(plate => plate.UserId == userId && plateKey != "" &&
            EF.Functions.ILike(plate.NormalizedValue, platePattern, "\\"));
        var assignments = from assignment in db.PlateAssignments.AsNoTracking()
            join plate in plates on assignment.LicensePlateId equals plate.Id
            where assignment.UserId == userId && assignment.DeletedAt == null
            select assignment.VehicleId;
        var observations = from observation in db.PlateObservations.AsNoTracking()
            join plate in plates on observation.LicensePlateId equals plate.Id
            join entry in db.DrivingEvents.AsNoTracking() on observation.DrivingEventId equals entry.Id
            where observation.UserId == userId && entry.UserId == userId && observation.DeletedAt == null && entry.DeletedAt == null
            select entry.VehicleId;
        var nameIds = names.Select(vehicle => vehicle.Id);
        var results = vehicles.Where(vehicle => nameIds.Contains(vehicle.Id) ||
            (vin != null && EF.Functions.ILike(vehicle.Vin!, vinPattern, "\\")) || assignments.Contains(vehicle.Id) || observations.Contains(vehicle.Id));
        var total = await results.LongCountAsync(cancellationToken);
        var rows = await results.OrderByDescending(vehicle => vin != null && vehicle.Vin == vin)
            .ThenBy(vehicle => vehicle.ManufacturerName).ThenBy(vehicle => vehicle.ModelName).ThenBy(vehicle => vehicle.Id)
            .Skip(checked((page - 1) * limit)).Take(limit).ToArrayAsync(cancellationToken);
        var currentPlates = await CurrentPlates.ReadAsync(db, userId, rows.Select(vehicle => vehicle.Id).ToArray(), today, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PrivateVehicleSearchPage(rows.Select(vehicle => new PrivateVehicleSearchHit(vehicle.Id, vehicle.ManufacturerName,
            vehicle.ModelName, vehicle.Nickname, vehicle.VehicleType, vehicle.BuildYear, vehicle.ModelYear, currentPlates.GetValueOrDefault(vehicle.Id))).ToArray(), total);
    }

    private static string EscapeLike(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);
}
