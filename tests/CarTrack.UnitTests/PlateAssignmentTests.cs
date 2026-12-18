using CarTrack.Domain.History;
using CarTrack.Domain.Plates;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class PlateAssignmentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ConfirmedAssignmentRetainsPrecisionAndInclusiveEnd()
    {
        var owner = Guid.CreateVersion7();
        var plate = LicensePlate.Create(owner, PlateNumber.FromInput("DE", "AB-C 123"));
        var assignment = PlateAssignment.Create(owner, Guid.CreateVersion7(), plate.Id, new PlateAssignmentProfile
        {
            ValidFrom = new HistoricalDate(2025), ValidUntil = new HistoricalDate(2028, 6), IsPrimary = true,
        }, Now);
        Assert.Equal(7, assignment.Id.Version);
        Assert.Equal(plate.Id, assignment.LicensePlateId);
        Assert.True(assignment.IsActiveOn(new DateOnly(2028, 6, 30)));
        Assert.False(assignment.IsActiveOn(new DateOnly(2028, 7, 1)));
        assignment.SetPrimary(false, Now);
        Assert.Equal(new HistoricalDate(2028, 6), assignment.ValidUntil);
        Assert.False(assignment.IsPrimary);
    }

    [Fact]
    public void ConfirmedTransitionRequiresExactDayAndObservationHasNoValidityInterval()
    {
        var owner = Guid.CreateVersion7();
        var plate = LicensePlate.Create(owner, PlateNumber.FromInput("DE", "AB-C 123"));
        var prior = Guid.CreateVersion7();
        var transition = new PlateTransition(prior, new DateOnly(2025, 6, 15));
        Assert.Throws<ArgumentException>(() => PlateAssignment.Create(owner, Guid.CreateVersion7(), plate.Id,
            new PlateAssignmentProfile { ValidFrom = new HistoricalDate(2025, 6) }, Now, transition));
        var eventId = Guid.CreateVersion7();
        var observation = PlateObservation.Create(owner, eventId, plate.Id, Now);
        Assert.Equal(eventId, observation.DrivingEventId);
        Assert.Equal(plate.Id, observation.LicensePlateId);
        observation.Delete(Guid.CreateVersion7(), Now);
        Assert.NotNull(observation.DeletedAt);
        observation.Restore(Now);
        Assert.Null(observation.DeletedAt);
    }
}
