namespace FitTrack.Api.Data.Seeding;

// One exercise of a seeded workout. WarmUp adds a light set in front of the working sets.
public sealed record SeedPlanExercise(string ImageKey, int Sets, int Reps, int? Rir, bool WarmUp = false, bool IsUnilateral = false, int? RepsMax = null);

public sealed record SeedPlanWorkout(string Name, IReadOnlyList<SeedPlanExercise> Exercises);

public sealed record SeedPlan(
    string TrainerUsername,
    string Name,
    string Description,
    string SplitType,
    int DurationWeeks,
    decimal Price,
    IReadOnlyList<SeedPlanWorkout> Workouts);

// Demo catalog plans of the verified trainers, built from the seeded exercises. The seed review in step 10.2 finalizes them.
public static class SeedPlans
{
    // Reps of the light set in front of the working sets.
    public const int WarmUpReps = 10;

    public static readonly IReadOnlyList<SeedPlan> All =
    [
        new("trainer", "Push / Pull / Legs za hipertrofiju", "Tri treninga u rotaciji za rast mišića, s naglaskom na sporo i kontrolisano izvođenje.",
            "Push / Pull / Legs", 12, 49.90m,
            [
                new("Push",
                [
                    new("barbell-bench-press", 3, 8, 2, WarmUp: true),
                    new("incline-dumbbell-press", 3, 10, 2, RepsMax: 12),
                    new("overhead-press", 3, 8, 2),
                    new("dumbbell-lateral-raise", 3, 15, 1, RepsMax: 20),
                    new("triceps-pushdown", 3, 12, 1, RepsMax: 15),
                ]),
                new("Pull",
                [
                    new("pull-up", 3, 8, 2),
                    new("barbell-row", 3, 8, 2, WarmUp: true),
                    new("seated-cable-row", 3, 10, 2, RepsMax: 12),
                    new("face-pull", 3, 15, 1),
                    new("barbell-curl", 3, 10, 1),
                    new("hammer-curl", 3, 12, 1, RepsMax: 15),
                ]),
                new("Legs",
                [
                    new("barbell-squat", 4, 6, 2, WarmUp: true),
                    new("romanian-deadlift", 3, 8, 2),
                    new("leg-press", 3, 12, 1, RepsMax: 15),
                    new("lying-leg-curl", 3, 12, 1),
                    new("standing-calf-raise", 4, 15, 1),
                ]),
            ]),
        new("trainer", "Cijelo tijelo za snagu", "Dva treninga cijelog tijela sedmično, s osnovnim vježbama i malim brojem ponavljanja.",
            "Cijelo tijelo", 8, 29.90m,
            [
                new("Trening A",
                [
                    new("barbell-squat", 3, 5, 2, WarmUp: true),
                    new("barbell-bench-press", 3, 5, 2, WarmUp: true),
                    new("barbell-row", 3, 5, 2),
                    new("cable-crunch", 3, 12, 1),
                ]),
                new("Trening B",
                [
                    new("deadlift", 3, 5, 2, WarmUp: true),
                    new("overhead-press", 3, 5, 2),
                    new("pull-up", 3, 6, 2),
                    new("hip-thrust", 3, 8, 2),
                    new("hanging-leg-raise", 3, 10, 1),
                ]),
            ]),
        new("trainer2", "Početnički gornji / donji dio", "Plan za početnike: četiri treninga sedmično na spravama i s lakim bučicama.",
            "Gornji / donji dio", 6, 19.90m,
            [
                new("Gornji dio",
                [
                    new("machine-chest-press", 3, 12, 2, RepsMax: 15),
                    new("one-arm-dumbbell-row", 3, 10, 2, IsUnilateral: true),
                    new("seated-dumbbell-press", 3, 12, 2, RepsMax: 15),
                    new("alternating-dumbbell-curl", 3, 12, 1, IsUnilateral: true),
                    new("triceps-pushdown", 3, 12, 1, RepsMax: 15),
                ]),
                new("Donji dio",
                [
                    new("leg-press", 3, 12, 2),
                    new("seated-leg-curl", 3, 12, 2),
                    new("bulgarian-split-squat", 3, 10, 2, IsUnilateral: true),
                    new("standing-calf-raise", 3, 15, 1),
                    new("cable-crunch", 3, 12, 1),
                ]),
            ]),
    ];
}
