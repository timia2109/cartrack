using System.Data;
using System.Text.Json;
using CarTrack.Application.History;
using CarTrack.Domain.History;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.History;

internal sealed class PostgresVehicleOdometerStore(CarTrackDbContext db) : IVehicleOdometerStore
{
    public async Task<IReadOnlyList<VehicleOdometerPoint>?> ReadAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is not null)
            return await ReadCoreAsync(userId, vehicleId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var result = await ReadCoreAsync(userId, vehicleId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    private async Task<IReadOnlyList<VehicleOdometerPoint>?> ReadCoreAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken)
    {
        var reference = await db.Vehicles.AsNoTracking().Where(vehicle => vehicle.Id == vehicleId && vehicle.UserId == userId && vehicle.DeletedAt == null)
            .Select(vehicle => new { vehicle.PhysicalVehicleId, vehicle.IsHistoricalSnapshot }).SingleOrDefaultAsync(cancellationToken);
        if (reference is null)
            return null;
        var physicalId = reference.PhysicalVehicleId;
        var retainedJson = await db.PhysicalVehicles.Where(row => row.Id == physicalId).Select(row => row.RetainedLegacyOdometerJson)
            .SingleAsync(cancellationToken);
        var retained = retainedJson is null ? [] : JsonSerializer.Deserialize<VehicleOdometerPoint[]>(retainedJson)
            ?? [];
        var measurements = await db.VehicleOdometerMeasurements.AsNoTracking().Where(row => row.PhysicalVehicleId == physicalId).ToArrayAsync(cancellationToken);
        var legacy = reference.IsHistoricalSnapshot ? [] : await (from vehicle in db.Vehicles.AsNoTracking()
            join period in db.OwnershipPeriods.AsNoTracking() on vehicle.Id equals period.VehicleId
            join reading in db.OdometerReadings.AsNoTracking() on period.Id equals reading.OwnershipPeriodId
            where vehicle.PhysicalVehicleId == physicalId && vehicle.DeletedAt == null && period.DeletedAt == null && reading.DeletedAt == null
            select reading).ToArrayAsync(cancellationToken);
        return measurements.Select(row => new VehicleOdometerPoint(row.Id, row.Kilometers, row.MeasuredAt, null, "Measurement"))
            .Concat(legacy.Select(row => new VehicleOdometerPoint(row.Id, row.Kilometers, null, VehicleOdometerDate.From(row.Date), row.Kind.ToString())))
            .Concat(retained).DistinctBy(row => row.Id).ToArray();
    }

    public Task<VehicleOdometerMeasurement?> FindRequestAsync(Guid physicalVehicleId, Guid userId, Guid requestId, CancellationToken cancellationToken) =>
        db.VehicleOdometerMeasurements.AsNoTracking().SingleOrDefaultAsync(row => row.PhysicalVehicleId == physicalVehicleId &&
            row.RecordedByUserId == userId && row.RequestId == requestId, cancellationToken);

    public async Task AppendAsync(VehicleOdometerMeasurement measurement, CancellationToken cancellationToken)
    {
        db.VehicleOdometerMeasurements.Add(measurement);
        await db.SaveChangesAsync(cancellationToken);
    }
}
