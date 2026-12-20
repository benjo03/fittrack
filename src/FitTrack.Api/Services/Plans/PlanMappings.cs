using FitTrack.Api.Dtos.PersonalPlans;
using FitTrack.Api.Dtos.Plans;
using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using FitTrack.Api.Services.Exercises;

namespace FitTrack.Api.Services.Plans;

// Mapping only: it never queries. Children come out ordered by their Order.
public static class PlanMappings
{
    public static double? RoundRating(double average) => Math.Round(average, PlanLimits.RatingDecimals);

    public static PlanResponse ToFullResponse(Plan plan, PlanRating rating, int activeClientCount, bool isPaid) =>
        ToResponse(plan, rating, activeClientCount, isPaid, isPreview: false, ToFullWorkouts(plan));

    public static PlanResponse ToPreviewResponse(Plan plan, PlanRating rating, bool isPaid, IReadOnlyList<PlanWorkoutResponse> workouts) =>
        ToResponse(plan, rating, activeClientCount: null, isPaid, isPreview: true, workouts);

    public static PlanWorkoutResponse ToPreviewWorkout(int id, string name, int order, IReadOnlyList<PlanExerciseResponse> exercises) =>
        new(id, name, order, exercises.Count, exercises);

    // A preview exercise has no sets: Sets stays null, so no reps, RIR or set types leave the server.
    public static PlanExerciseResponse ToPreviewExercise(int id, int exerciseId, string name, string muscleGroupName, string? imagePath, int order) =>
        new(id, exerciseId, name, muscleGroupName, ExerciseMappings.ImageUrl(exerciseId, imagePath), order, Sets: null);

    private static PlanResponse ToResponse(
        Plan plan,
        PlanRating rating,
        int? activeClientCount,
        bool isPaid,
        bool isPreview,
        IReadOnlyList<PlanWorkoutResponse> workouts) => new(
        plan.Id,
        plan.Name,
        plan.Description,
        plan.SplitTypeId,
        plan.SplitType.Name,
        plan.DurationWeeks!.Value,
        plan.Price,
        ImageUrl: null,
        plan.TrainerId!.Value,
        plan.Trainer!.FirstName + " " + plan.Trainer.LastName,
        plan.IsPublished,
        isPreview,
        rating.Average,
        rating.Count,
        isPaid,
        activeClientCount,
        plan.CreatedAt,
        workouts);

    public static PersonalPlanResponse ToPersonalResponse(Plan plan) => new(
        plan.Id,
        plan.Name,
        plan.Description,
        plan.SplitTypeId,
        plan.SplitType.Name,
        plan.CreatedAt,
        ToFullWorkouts(plan));

    private static List<PlanWorkoutResponse> ToFullWorkouts(Plan plan) => plan.Workouts
        .OrderBy(workout => workout.Order)
        .ThenBy(workout => workout.Id)
        .Select(workout => new PlanWorkoutResponse(
            workout.Id,
            workout.Name,
            workout.Order,
            workout.Exercises.Count,
            workout.Exercises
                .OrderBy(exercise => exercise.Order)
                .ThenBy(exercise => exercise.Id)
                .Select(ToExercise)
                .ToList()))
        .ToList();

    private static PlanExerciseResponse ToExercise(PlanExercise item) => new(
        item.Id,
        item.ExerciseId,
        item.Exercise.Name,
        item.Exercise.MuscleGroup.Name,
        ExerciseMappings.ImageUrl(item.ExerciseId, item.Exercise.ImagePath),
        item.Order,
        item.Sets
            .OrderBy(set => set.Order)
            .ThenBy(set => set.Id)
            .Select(set => new PlanSetResponse(set.Id, set.Order, set.SetType, set.TargetReps, set.TargetRepsMax, set.TargetRir, set.IsUnilateral))
            .ToList());
}
