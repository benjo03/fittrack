namespace FitTrack.Api.Dtos.Workouts;

// Both ends are instants: From is inclusive, To is the exclusive upper bound. The app sends the start of the
// first chosen local day as From and the start of the day after the last chosen local day as To, so the
// last chosen day is included whole, whatever the length of that day.
public sealed class WorkoutHistoryFilter
{
    public DateTime? From { get; init; }

    public DateTime? To { get; init; }
}

public sealed record WorkoutHistoryItemResponse(
    int Id,
    string Name,
    DateTime StartedAt,
    DateTime EndedAt,
    int ExerciseCount,
    int CompletedSetCount,
    decimal VolumeKg);
