using CarTrack.Application.Plates;
using CarTrack.Domain.History;
using CarTrack.Domain.Plates;

namespace CarTrack.Application.RecycleBin;

public sealed record RestoreVinCorrection(string? Vin, bool ConfirmHistoricalVin);
public sealed record RestoreDrivingCorrection(Guid Id, DrivingEventProfile Profile, bool ConfirmManualReplacement, bool ConfirmOverlap);
public sealed record RestoreOwnershipCorrection(Guid Id, OwnershipProfile Profile, Guid? ConfirmFrom, Guid? ConfirmTo);
public sealed record RestoreReadingCorrection(Guid Id, OdometerReadingProfile Profile);
public sealed record RestoreAssignmentCorrection(Guid Id, PlateSelection Plate, PlateAssignmentProfile Profile, Guid? ConfirmFrom, Guid? ConfirmTo);
public sealed record RestoreObservationCorrection(Guid Id, PlateSelection Plate);
public sealed record RestoreRequest
{
    public RestoreVinCorrection? Vin { get; init; }
    public IReadOnlyList<RestoreDrivingCorrection> Driving { get; init; } = [];
    public IReadOnlyList<RestoreOwnershipCorrection> Ownership { get; init; } = [];
    public IReadOnlyList<RestoreReadingCorrection> Readings { get; init; } = [];
    public IReadOnlyList<RestoreAssignmentCorrection> Assignments { get; init; } = [];
    public IReadOnlyList<RestoreObservationCorrection> Observations { get; init; } = [];
}

public sealed record RestoreConflict(RecycleKind Kind, Guid Id, string Code, Guid? ConflictingId = null, RecycleKind? ConflictingKind = null);
public sealed record RestoreResult(bool Restored, IReadOnlyList<RestoreConflict> Conflicts, IReadOnlyList<string> Warnings);
