using CarTrack.Domain.History;

namespace CarTrack.Application.History;

public sealed class OwnershipConflictException(string code, Guid conflictingPeriodId)
    : InvalidOperationException("The ownership periods conflict.")
{
    public string Code { get; } = code;
    public Guid ConflictingPeriodId { get; } = conflictingPeriodId;
}

public sealed record OwnershipChange(OwnershipPeriod Period, OwnershipProfile Profile, OwnershipTransition? Transition);

public sealed record OwnershipPlan(OwnershipProfile Profile, OwnershipTransition? Transition,
    IReadOnlyList<OwnershipChange> OtherChanges, IReadOnlyList<string> Warnings);

public static class OwnershipRules
{
    public static OwnershipPlan Evaluate(OwnershipPeriod candidate, OwnershipProfile profile, IReadOnlyList<OwnershipPeriod> others,
        DateOnly today, Guid? confirmFromPeriodId, Guid? confirmToPeriodId)
    {
        if (profile.From is { } start && start.Earliest > today ||
            profile.Status == OwnershipStatus.Ended && profile.Until is { } end && end.Earliest > today)
            throw new HistoryValidationException("future_ownership_date");
        if (profile.From is { } from)
            _ = new ConfirmedDateInterval(from, profile.Until);
        var interval = KnownInterval(profile);
        var changes = new Dictionary<Guid, OwnershipChange>();
        var warnings = new HashSet<string>(StringComparer.Ordinal);
        OwnershipTransition? predecessor = null;
        Guid? successor = null;

        foreach (var other in others.Where(period => period.Id != candidate.Id && period.DeletedAt is null))
        {
            var fromDay = SharedDay(other.Until, profile.From);
            var toDay = SharedDay(profile.Until, other.From);
            var differentType = profile.Type != other.Type;
            var confirmedFrom = differentType && fromDay.HasValue &&
                (confirmFromPeriodId == other.Id || candidate.TransitionFromPeriodId == other.Id && candidate.TransitionOn == fromDay);
            var confirmedTo = differentType && toDay.HasValue &&
                (confirmToPeriodId == other.Id || other.TransitionFromPeriodId == candidate.Id && other.TransitionOn == toDay);
            if (confirmedFrom && confirmedTo)
                throw new HistoryValidationException("invalid_ownership_transition");

            var otherProfile = other.GetProfile();
            var otherTransition = ExistingTransition(other);
            if (confirmedFrom)
            {
                if (predecessor is not null)
                    throw new OwnershipConflictException("ownership_overlap", other.Id);
                predecessor = new OwnershipTransition(other.Id, fromDay!.Value);
                otherProfile = otherProfile with { Status = OwnershipStatus.Ended };
                if (otherTransition?.PreviousPeriodId == candidate.Id)
                    otherTransition = null;
            }
            else if (confirmedTo)
            {
                if (successor is not null)
                    throw new OwnershipConflictException("ownership_overlap", other.Id);
                successor = other.Id;
                profile = profile with { Status = OwnershipStatus.Ended };
                otherTransition = new OwnershipTransition(candidate.Id, toDay!.Value);
            }
            else
            {
                if (differentType && (fromDay.HasValue || toDay.HasValue))
                    throw new OwnershipConflictException("ownership_transition_confirmation_required", other.Id);
                var overlap = interval is not null && other.GetKnownInterval() is { } otherInterval
                    ? interval.OverlapWith(otherInterval) : DateIntervalOverlap.None;
                if (overlap == DateIntervalOverlap.Definite)
                    throw new OwnershipConflictException("ownership_overlap", other.Id);
                if (overlap == DateIntervalOverlap.Possible)
                    warnings.Add("ownership_possible_overlap");
                if (otherTransition?.PreviousPeriodId == candidate.Id)
                    otherTransition = null;
            }
            if (otherProfile != other.GetProfile() || otherTransition != ExistingTransition(other))
                changes.Add(other.Id, new OwnershipChange(other, otherProfile, otherTransition));
        }

        if (confirmFromPeriodId is not null && predecessor?.PreviousPeriodId != confirmFromPeriodId ||
            confirmToPeriodId is not null && successor != confirmToPeriodId)
            throw new HistoryValidationException("invalid_ownership_transition");
        if (IsCurrent(profile, today))
        {
            var otherCurrent = others.FirstOrDefault(other => other.Id != candidate.Id && other.DeletedAt is null &&
                IsCurrent(changes.TryGetValue(other.Id, out var change) ? change.Profile : other.GetProfile(), today));
            if (otherCurrent is not null)
                throw new OwnershipConflictException("ownership_current_exists", otherCurrent.Id);
        }
        return new OwnershipPlan(profile, predecessor, changes.Values.ToArray(), warnings.Order(StringComparer.Ordinal).ToArray());
    }

    public static OwnershipTransition? ExistingTransition(OwnershipPeriod period) =>
        period.TransitionFromPeriodId is { } previous && period.TransitionOn is { } day ? new OwnershipTransition(previous, day) : null;

    private static ConfirmedDateInterval? KnownInterval(OwnershipProfile profile) => profile.From is { } start &&
        (profile.Status == OwnershipStatus.Current || profile.Until is not null) ? new ConfirmedDateInterval(start, profile.Until) : null;

    private static DateOnly? SharedDay(HistoricalDate? end, HistoricalDate? start) =>
        end is { Precision: HistoricalDatePrecision.Day } && start is { Precision: HistoricalDatePrecision.Day } && end == start
            ? end.Earliest : null;

    private static bool IsCurrent(OwnershipProfile profile, DateOnly today) => profile.Status == OwnershipStatus.Current &&
        (profile.From is null || profile.From.Earliest <= today) && (profile.Until is null || profile.Until.Latest >= today);
}
