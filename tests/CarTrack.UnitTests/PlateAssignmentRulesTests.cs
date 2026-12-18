using CarTrack.Application.Plates;
using CarTrack.Domain.History;
using CarTrack.Domain.Plates;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class PlateAssignmentRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Owner = Guid.CreateVersion7();
    private static readonly Guid Plate = Guid.CreateVersion7();

    [Fact]
    public void DefiniteCrossVehicleOverlapIsRejectedEvenWithFalseTransitionConfirmation()
    {
        var first = Assignment(new HistoricalDate(2020), null);
        var second = Assignment(new HistoricalDate(2021), new HistoricalDate(2025));
        var conflict = Assert.Throws<PlateAssignmentConflictException>(() => PlateAssignmentRules.Evaluate(second, Plate,
            second.GetProfile(), [first], Today, first.Id, null));
        Assert.Equal("plate_interval_overlap", conflict.Code);
    }

    [Fact]
    public void ExactSharedDayRequiresConfirmationWhileAmbiguousOverlapWarns()
    {
        var day = new HistoricalDate(2025, 6, 15);
        var first = Assignment(new HistoricalDate(2020), day);
        var next = Assignment(day, null);
        Assert.Equal("plate_transition_confirmation_required", Assert.Throws<PlateAssignmentConflictException>(() => PlateAssignmentRules.Evaluate(next,
            Plate, next.GetProfile(), [first], Today, null, null)).Code);
        var plan = PlateAssignmentRules.Evaluate(next, Plate, next.GetProfile(), [first], Today, first.Id, null);
        Assert.Equal(first.Id, plan.Transition!.PreviousAssignmentId);
        var uncertain = Assignment(new HistoricalDate(2025, 6), null);
        Assert.Contains("plate_interval_possible_overlap", PlateAssignmentRules.Evaluate(uncertain, Plate, uncertain.GetProfile(), [first], Today, null, null).Warnings);
    }

    private static PlateAssignment Assignment(HistoricalDate start, HistoricalDate? end) => PlateAssignment.Create(Owner, Guid.CreateVersion7(), Plate,
        new PlateAssignmentProfile { ValidFrom = start, ValidUntil = end }, Now);
}
