using CarTrack.Application.History;
using CarTrack.Domain.History;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class OwnershipRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Owner = Guid.CreateVersion7();
    private static readonly Guid Vehicle = Guid.CreateVersion7();

    [Fact]
    public void ConfirmedSameDaySwitchEndsPreviousPeriodAndRecordsDirection()
    {
        var switchDay = new HistoricalDate(2026, 12, 18);
        var previous = Period(new OwnershipProfile { From = new HistoricalDate(2020), Until = switchDay, Type = OwnershipType.Leasing });
        var current = Period(new OwnershipProfile { From = switchDay, Type = OwnershipType.Ownership });
        var conflict = Assert.Throws<OwnershipConflictException>(() => OwnershipRules.Evaluate(current, current.GetProfile(), [previous], Today, null, null));
        Assert.Equal("ownership_transition_confirmation_required", conflict.Code);
        var plan = OwnershipRules.Evaluate(current, current.GetProfile(), [previous], Today, previous.Id, null);
        Assert.Equal(previous.Id, plan.Transition!.PreviousPeriodId);
        Assert.Equal(Today, plan.Transition.Day);
        Assert.Equal(OwnershipStatus.Ended, Assert.Single(plan.OtherChanges).Profile.Status);
        current.Change(plan.Profile, Now, plan.Transition);
        previous.Change(plan.OtherChanges[0].Profile, Now);
        Assert.Empty(OwnershipRules.Evaluate(current, current.GetProfile(), [previous], Today, null, null).OtherChanges);
    }

    [Fact]
    public void DefiniteLongOverlapIsRejectedAndPossibleOverlapWarns()
    {
        var previous = Period(new OwnershipProfile { From = new HistoricalDate(2020), Until = new HistoricalDate(2021, 6), Status = OwnershipStatus.Ended });
        var overlapping = Period(new OwnershipProfile { From = new HistoricalDate(2021, 5), Until = new HistoricalDate(2022), Status = OwnershipStatus.Ended });
        Assert.Equal("ownership_overlap", Assert.Throws<OwnershipConflictException>(() => OwnershipRules.Evaluate(overlapping,
            overlapping.GetProfile(), [previous], Today, null, null)).Code);
        var uncertain = Period(new OwnershipProfile { From = new HistoricalDate(2021), Until = new HistoricalDate(2022), Status = OwnershipStatus.Ended });
        Assert.Contains("ownership_possible_overlap", OwnershipRules.Evaluate(uncertain, uncertain.GetProfile(), [previous], Today, null, null).Warnings);
    }

    [Fact]
    public void UnknownBeginCannotCreateTwoCurrentPeriods()
    {
        var first = Period(new OwnershipProfile());
        var next = Period(new OwnershipProfile());
        Assert.Equal("ownership_current_exists", Assert.Throws<OwnershipConflictException>(() => OwnershipRules.Evaluate(next,
            next.GetProfile(), [first], Today, null, null)).Code);
    }

    private static OwnershipPeriod Period(OwnershipProfile profile) => OwnershipPeriod.Create(Owner, Vehicle, profile, Now);
}
