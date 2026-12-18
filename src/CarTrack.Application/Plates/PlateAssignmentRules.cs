using CarTrack.Application.History;
using CarTrack.Domain.History;
using CarTrack.Domain.Plates;

namespace CarTrack.Application.Plates;

public sealed class PlateAssignmentConflictException(string code, Guid conflictingAssignmentId)
    : InvalidOperationException("The license plate assignments conflict.")
{
    public string Code { get; } = code;
    public Guid ConflictingAssignmentId { get; } = conflictingAssignmentId;
}

public sealed record PlateTransitionChange(PlateAssignment Assignment, PlateTransition? Transition);
public sealed record PlateAssignmentPlan(PlateTransition? Transition, IReadOnlyList<PlateTransitionChange> OtherChanges, IReadOnlyList<string> Warnings);

public static class PlateAssignmentRules
{
    public static PlateAssignmentPlan Evaluate(PlateAssignment candidate, Guid plateId, PlateAssignmentProfile profile,
        IReadOnlyList<PlateAssignment> others, DateOnly today, Guid? confirmFrom, Guid? confirmTo)
    {
        if (profile.ValidFrom.Earliest > today)
            throw new HistoryValidationException("future_plate_assignment_date");
        var interval = new ConfirmedDateInterval(profile.ValidFrom, profile.ValidUntil);
        var changes = new List<PlateTransitionChange>();
        var warnings = new HashSet<string>(StringComparer.Ordinal);
        PlateTransition? predecessor = null;
        Guid? successor = null;
        foreach (var other in others.Where(row => row.Id != candidate.Id && row.DeletedAt is null))
        {
            var otherTransition = other.GetTransition();
            if (other.LicensePlateId != plateId)
            {
                if (otherTransition?.PreviousAssignmentId == candidate.Id)
                    changes.Add(new PlateTransitionChange(other, null));
                continue;
            }
            if (other.VehicleId == candidate.VehicleId)
                continue;

            var fromDay = SharedDay(other.ValidUntil, profile.ValidFrom);
            var toDay = SharedDay(profile.ValidUntil, other.ValidFrom);
            var confirmedFrom = fromDay.HasValue && (confirmFrom == other.Id || candidate.LicensePlateId == plateId &&
                candidate.TransitionFromAssignmentId == other.Id && candidate.TransitionOn == fromDay);
            var confirmedTo = toDay.HasValue && (confirmTo == other.Id || candidate.LicensePlateId == plateId &&
                other.TransitionFromAssignmentId == candidate.Id && other.TransitionOn == toDay);
            if (confirmedFrom && confirmedTo)
                throw new HistoryValidationException("invalid_plate_transition");
            if (confirmedFrom)
            {
                if (predecessor is not null)
                    throw new PlateAssignmentConflictException("plate_interval_overlap", other.Id);
                predecessor = new PlateTransition(other.Id, fromDay!.Value);
                if (otherTransition?.PreviousAssignmentId == candidate.Id)
                    otherTransition = null;
            }
            else if (confirmedTo)
            {
                if (successor is not null)
                    throw new PlateAssignmentConflictException("plate_interval_overlap", other.Id);
                successor = other.Id;
                otherTransition = new PlateTransition(candidate.Id, toDay!.Value);
            }
            else
            {
                var overlap = interval.OverlapWith(other.GetInterval());
                if (overlap == DateIntervalOverlap.Definite)
                    throw new PlateAssignmentConflictException(fromDay.HasValue || toDay.HasValue
                        ? "plate_transition_confirmation_required" : "plate_interval_overlap", other.Id);
                if (overlap == DateIntervalOverlap.Possible)
                    warnings.Add("plate_interval_possible_overlap");
                if (otherTransition?.PreviousAssignmentId == candidate.Id)
                    otherTransition = null;
            }
            if (otherTransition != other.GetTransition())
                changes.Add(new PlateTransitionChange(other, otherTransition));
        }
        if (confirmFrom is not null && predecessor?.PreviousAssignmentId != confirmFrom || confirmTo is not null && successor != confirmTo)
            throw new HistoryValidationException("invalid_plate_transition");
        return new PlateAssignmentPlan(predecessor, changes, warnings.Order(StringComparer.Ordinal).ToArray());
    }

    private static DateOnly? SharedDay(HistoricalDate? end, HistoricalDate? start) =>
        end is { Precision: HistoricalDatePrecision.Day } && start is { Precision: HistoricalDatePrecision.Day } && end == start
            ? end.Earliest : null;
}
