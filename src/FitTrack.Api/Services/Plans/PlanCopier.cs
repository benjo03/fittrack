using FitTrack.Api.Entities;

namespace FitTrack.Api.Services.Plans;

// The personal copy a client gets when a purchase is confirmed. Every field of every set is copied, so the
// client's plan is exactly what the trainer sold. The source must be loaded with its whole tree.
public static class PlanCopier
{
    public static Plan Copy(Plan source) => new()
    {
        TrainerId = source.TrainerId,
        Name = source.Name,
        Description = source.Description,
        SplitTypeId = source.SplitTypeId,
        DurationWeeks = source.DurationWeeks,
        Price = source.Price,
        ImagePath = source.ImagePath,
        IsTemplate = false,
        SourcePlanId = source.Id,
        IsPublished = false,
        IsDeleted = false,
        CreatedAt = DateTime.UtcNow,
        Workouts = source.Workouts
            .OrderBy(workout => workout.Order).ThenBy(workout => workout.Id)
            .Select(workout => new PlanWorkout
            {
                Name = workout.Name,
                Order = workout.Order,
                Exercises = workout.Exercises
                    .OrderBy(exercise => exercise.Order).ThenBy(exercise => exercise.Id)
                    .Select(exercise => new PlanExercise
                    {
                        ExerciseId = exercise.ExerciseId,
                        Order = exercise.Order,
                        Sets = exercise.Sets
                            .OrderBy(set => set.Order).ThenBy(set => set.Id)
                            .Select(set => new PlanExerciseSet
                            {
                                Order = set.Order,
                                SetType = set.SetType,
                                TargetReps = set.TargetReps,
                                TargetRepsMax = set.TargetRepsMax,
                                TargetRir = set.TargetRir,
                                IsUnilateral = set.IsUnilateral,
                            })
                            .ToList(),
                    })
                    .ToList(),
            })
            .ToList(),
    };
}
