using CarTrack.Domain.History;
using CarTrack.Domain.Plates;
using CarTrack.Domain.Vehicles;

namespace CarTrack.Application.Vehicles;

public sealed record LookupAssignmentMatch(LookupAssignment Match, bool ExactPlateIdentity, bool ConfirmedTransitionDay);
public sealed record LookupObservationMatch(LookupObservation Match, bool ExactPlateIdentity);
public sealed record VehicleLookupResult(VehicleLookupSummary? VinVehicle, IReadOnlyList<LookupAssignmentMatch> Confirmed,
    IReadOnlyList<LookupAssignmentMatch> Earlier, IReadOnlyList<LookupAssignmentMatch> Possible,
    IReadOnlyList<LookupAssignmentMatch> Undated, IReadOnlyList<LookupObservationMatch> Observations);

public sealed class VehicleLookupService(IVehicleLookupStore store)
{
    public async Task<VehicleLookupResult> LookupAsync(Guid userId, string? vin, PlateNumber? plate, HistoricalDate? date,
        CancellationToken cancellationToken)
    {
        var normalizedVin = VehicleIdentificationNumber.FromInput(vin);
        var vehicle = normalizedVin is null ? null : await store.FindByVinAsync(userId, normalizedVin.NormalizedValue, cancellationToken);
        if (plate is null)
            return new VehicleLookupResult(vehicle, [], [], [], [], []);
        var data = await store.FindByPlateAsync(userId, plate, cancellationToken);
        var confirmed = new List<LookupAssignmentMatch>();
        var earlier = new List<LookupAssignmentMatch>();
        var possible = new List<LookupAssignmentMatch>();
        var undated = new List<LookupAssignmentMatch>();
        var day = date is { Precision: HistoricalDatePrecision.Day } ? date.Earliest : (DateOnly?)null;
        var assignmentIds = data.Assignments.Select(row => row.Assignment.Id).ToHashSet();
        var transitionIds = data.Assignments.Where(row => day.HasValue && row.Assignment.TransitionOn == day && row.Assignment.TransitionFromAssignmentId is { } previous && assignmentIds.Contains(previous))
            .SelectMany(row => new[] { row.Assignment.Id, row.Assignment.TransitionFromAssignmentId!.Value }).ToHashSet();
        var requested = date is null ? null : new ConfirmedDateInterval(date, date);
        foreach (var row in data.Assignments)
        {
            var match = new LookupAssignmentMatch(row, IsExact(plate, row.Plate), transitionIds.Contains(row.Assignment.Id));
            if (requested is null)
            {
                undated.Add(match);
                continue;
            }
            var overlap = row.Assignment.GetInterval().OverlapWith(requested);
            if (overlap == DateIntervalOverlap.Definite)
                confirmed.Add(match);
            else if (overlap == DateIntervalOverlap.Possible)
                possible.Add(match);
            else if (row.Assignment.ValidUntil is { } end && end.Latest < date!.Earliest)
                earlier.Add(match);
        }
        return new VehicleLookupResult(vehicle, confirmed, earlier, possible, undated,
            data.Observations.Select(row => new LookupObservationMatch(row, IsExact(plate, row.Plate))).ToArray());
    }

    private static bool IsExact(PlateNumber input, LicensePlate plate) => input.CanonicalValue is not null && input.CanonicalValue == plate.CanonicalValue;
}
