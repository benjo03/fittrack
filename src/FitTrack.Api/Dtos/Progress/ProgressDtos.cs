namespace FitTrack.Api.Dtos.Progress;

public sealed class ProgressRangeRequest
{
    public int? Weeks { get; set; }
}

public sealed record WeightPointResponse(DateOnly Date, decimal WeightKg);

// The target of the current goal travels with the series, so the chart can draw it. Both are null without one.
public sealed record WeightProgressResponse(
    IReadOnlyList<WeightPointResponse> Points,
    decimal? TargetWeightKg,
    DateOnly? TargetDate);

public sealed record MuscleGroupVolumeResponse(string MuscleGroupName, decimal VolumeKg);

public sealed record WeekVolumeResponse(DateOnly WeekStart, IReadOnlyList<MuscleGroupVolumeResponse> MuscleGroups);

// Every week of the period, oldest first, also the ones without a workout.
public sealed record VolumeProgressResponse(IReadOnlyList<WeekVolumeResponse> Weeks);

public sealed record ExerciseRecordResponse(
    string ExerciseName,
    string MuscleGroupName,
    string? ImageUrl,
    decimal MaxWeightKg,
    int MaxReps,
    decimal BestSetVolumeKg);
