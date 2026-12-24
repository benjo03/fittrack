using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Dtos.Workouts;

// Start empty (no PlanWorkoutId) or from a plan workout. The name is optional: a plan workout lends its own name.
public sealed class StartWorkoutRequest
{
    private string? _name;

    [Range(1, int.MaxValue, ErrorMessage = WorkoutMessages.PlanWorkoutNotFound)]
    public int? PlanWorkoutId { get; init; }

    [StringLength(WorkoutLimits.NameMaxLength, MinimumLength = WorkoutLimits.NameMinLength, ErrorMessage = WorkoutMessages.NameLength)]
    public string? Name
    {
        get => _name;
        init => _name = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

public sealed class AddWorkoutExerciseRequest
{
    [Range(1, int.MaxValue, ErrorMessage = WorkoutMessages.ExerciseRequired)]
    public int ExerciseId { get; init; }
}

// The exercise that takes the place of the exercise in the route.
public sealed class SwapWorkoutExerciseRequest
{
    [Range(1, int.MaxValue, ErrorMessage = WorkoutMessages.ExerciseRequired)]
    public int ExerciseId { get; init; }
}

// The ids of the exercises of the workout (as returned by the API) in the new order.
public sealed class ReorderExercisesRequest
{
    [Required(ErrorMessage = WorkoutMessages.OrderMismatch)]
    public List<int> ExerciseIds { get; init; } = [];
}

// A unilateral set carries RepsLeft and RepsRight and no Reps; any other set carries Reps only.
public sealed class WorkoutSetRequest : IValidatableObject
{
    [EnumDataType(typeof(SetType), ErrorMessage = WorkoutMessages.SetTypeInvalid)]
    public SetType SetType { get; init; }

    [Range(typeof(decimal), WorkoutLimits.MinWeightText, WorkoutLimits.MaxWeightText, ErrorMessage = WorkoutMessages.Weight, ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal WeightKg { get; init; }

    [Range(PlanLimits.MinReps, PlanLimits.MaxReps, ErrorMessage = WorkoutMessages.Reps)]
    public int? Reps { get; init; }

    public bool IsUnilateral { get; init; }

    [Range(PlanLimits.MinReps, PlanLimits.MaxReps, ErrorMessage = WorkoutMessages.RepsLeft)]
    public int? RepsLeft { get; init; }

    [Range(PlanLimits.MinReps, PlanLimits.MaxReps, ErrorMessage = WorkoutMessages.RepsRight)]
    public int? RepsRight { get; init; }

    [Range(PlanLimits.MinRir, PlanLimits.MaxRir, ErrorMessage = WorkoutMessages.Rir)]
    public int? Rir { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (IsUnilateral)
        {
            if (RepsLeft is null)
            {
                yield return new ValidationResult(WorkoutMessages.RepsLeft, [nameof(RepsLeft)]);
            }

            if (RepsRight is null)
            {
                yield return new ValidationResult(WorkoutMessages.RepsRight, [nameof(RepsRight)]);
            }

            if (Reps is not null)
            {
                yield return new ValidationResult(WorkoutMessages.RepsNotForUnilateral, [nameof(Reps)]);
            }

            yield break;
        }

        if (Reps is null)
        {
            yield return new ValidationResult(WorkoutMessages.Reps, [nameof(Reps)]);
        }

        if (RepsLeft is not null)
        {
            yield return new ValidationResult(WorkoutMessages.SidesOnlyForUnilateral, [nameof(RepsLeft)]);
        }

        if (RepsRight is not null)
        {
            yield return new ValidationResult(WorkoutMessages.SidesOnlyForUnilateral, [nameof(RepsRight)]);
        }
    }
}

// EndedAt goes with the Custom end mode only: Now is the server's current time and LastSet the last completed set.
// UpdateRoutine asks to copy the swapped exercises into the client's own plan; it is refused for any other workout.
public sealed class FinishWorkoutRequest : IValidatableObject
{
    [EnumDataType(typeof(WorkoutEndMode), ErrorMessage = WorkoutMessages.EndModeInvalid)]
    public WorkoutEndMode EndMode { get; init; }

    public DateTime? EndedAt { get; init; }

    public bool UpdateRoutine { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndMode == WorkoutEndMode.Custom && EndedAt is null)
        {
            yield return new ValidationResult(WorkoutMessages.EndedAtRequired, [nameof(EndedAt)]);
        }
        else if (EndMode != WorkoutEndMode.Custom && EndedAt is not null)
        {
            yield return new ValidationResult(WorkoutMessages.EndedAtOnlyCustom, [nameof(EndedAt)]);
        }
    }
}

// The corrected end time of a finished workout.
public sealed class UpdateWorkoutEndRequest
{
    [Required(ErrorMessage = WorkoutMessages.EndedAtRequired)]
    public DateTime? EndedAt { get; init; }
}
