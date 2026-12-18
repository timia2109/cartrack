using CarTrack.Application.History;
using CarTrack.Application.Plates;
using CarTrack.Domain.History;
using CarTrack.Domain.Plates;
using CarTrack.Domain.Vehicles;

namespace CarTrack.Application.Vehicles;

public sealed record CaptureDriving(DrivingEventProfile Profile, bool ConfirmManualReplacement, bool ConfirmOverlap);
public sealed record CaptureOwnership(OwnershipProfile Profile, Guid? ConfirmFrom, Guid? ConfirmTo);
public sealed record CaptureAssignment(PlateSelection Plate, PlateAssignmentProfile Profile, Guid? ConfirmFrom, Guid? ConfirmTo);
public sealed record VehicleCaptureRequest(Guid? ExistingVehicleId, VehicleProfile? NewVehicle, bool ConfirmHistoricalVin,
    CaptureDriving? Driving, CaptureOwnership? Ownership, CaptureAssignment? Assignment, PlateSelection? Observation);
public sealed record VehicleCaptureResult(Guid VehicleId, Guid? DrivingEventId, Guid? OwnershipPeriodId, Guid? PlateAssignmentId,
    Guid? PlateObservationId, IReadOnlyList<string> Warnings);

public sealed class VehicleCaptureService(VehicleService vehicles, DrivingEventService driving, OwnershipService ownership,
    PlateService plates, IVehicleHistoryLock historyLock)
{
    public async Task<VehicleCaptureResult?> CaptureAsync(Guid userId, VehicleCaptureRequest request, CancellationToken cancellationToken)
    {
        if (request.ExistingVehicleId.HasValue == (request.NewVehicle is not null) ||
            (request.Driving is not null) == (request.Ownership is not null) ||
            request.Observation is not null && (request.Driving is null || request.Assignment is not null))
            throw new VehicleValidationException("invalid_vehicle_capture");

        // Catalog resolution may use its own read transaction. Complete it before the private write transaction.
        var prepared = request.NewVehicle is null ? null : await vehicles.PrepareNewAsync(userId, request.NewVehicle,
            request.ConfirmHistoricalVin, cancellationToken);
        await using var transaction = prepared is not null
            ? await historyLock.BeginNewAsync(prepared.Vehicle, cancellationToken)
            : await historyLock.TryLockAsync(userId, request.ExistingVehicleId!.Value, cancellationToken);
        if (transaction is null)
            return null;

        var vehicleId = transaction.Vehicle.Id;
        var warnings = prepared?.Warnings.ToList() ?? [];
        Guid? eventId = null, periodId = null, assignmentId = null, observationId = null;
        if (request.Driving is { } drive)
        {
            var result = await driving.CreateWithinTransactionAsync(userId, vehicleId, drive.Profile, drive.ConfirmManualReplacement,
                drive.ConfirmOverlap, cancellationToken);
            eventId = result.Event.Id;
            warnings.AddRange(result.Warnings);
            if (request.Observation is { } plate)
            {
                var observation = await plates.WriteObservationWithinTransactionAsync(userId, vehicleId, result.Event.Id,
                    null, null, plate, cancellationToken);
                if (observation is null)
                    return null;
                observationId = observation.Observation.Id;
            }
        }
        else if (request.Ownership is { } own)
        {
            var result = await ownership.WritePeriodWithinTransactionAsync(userId, vehicleId, null, null, own.Profile,
                own.ConfirmFrom, own.ConfirmTo, cancellationToken);
            if (result is null)
                return null;
            periodId = result.Details.Period.Id;
            warnings.AddRange(result.Warnings);
        }
        if (request.Assignment is { } assignment)
        {
            var result = await plates.WriteAssignmentWithinTransactionAsync(userId, vehicleId, null, null, assignment.Plate,
                assignment.Profile, assignment.ConfirmFrom, assignment.ConfirmTo, cancellationToken);
            if (result is null)
                return null;
            assignmentId = result.Detail.Assignment.Id;
            warnings.AddRange(result.Warnings);
        }
        await transaction.CommitAsync(cancellationToken);
        return new VehicleCaptureResult(vehicleId, eventId, periodId, assignmentId, observationId, warnings);
    }
}
