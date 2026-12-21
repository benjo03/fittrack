namespace FitTrack.Api.Constants;

// Every limit of a logged workout in one place. Reps and RIR use the same bounds as plan sets.
public static class WorkoutLimits
{
    public const int NameMinLength = 2;
    public const int NameMaxLength = FieldLengths.Name;
    public const int MaxExercises = 30;
    public const int MaxSetsPerExercise = 20;

    public const string MinWeightText = "0";
    public const string MaxWeightText = "1000";

    // A phone clock may run a little ahead of the server: an end time up to this far in the future is accepted.
    public static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(2);
}
