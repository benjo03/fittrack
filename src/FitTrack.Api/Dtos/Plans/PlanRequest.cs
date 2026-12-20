using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Plans;

// The whole plan in one request. Ids inside are optional: on update an item with an id is changed in place,
// an item without one is added and an item that is missing is removed. On create no item may have an id.
// Order is never sent: the position in each list is the order.
public sealed class PlanRequest
{
    private string _name = string.Empty;
    private string? _description;

    [StringLength(PlanLimits.NameMaxLength, MinimumLength = PlanLimits.NameMinLength, ErrorMessage = PlanMessages.NameLength)]
    [Required(ErrorMessage = PlanMessages.NameLength)]
    public string Name
    {
        get => _name;
        init => _name = value?.Trim() ?? string.Empty;
    }

    [StringLength(PlanLimits.DescriptionMaxLength, ErrorMessage = PlanMessages.DescriptionLength)]
    public string? Description
    {
        get => _description;
        init => _description = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    [Range(1, int.MaxValue, ErrorMessage = PlanMessages.SplitTypeRequired)]
    public int SplitTypeId { get; init; }

    [Range(PlanLimits.MinWeeks, PlanLimits.MaxWeeks, ErrorMessage = PlanMessages.Weeks)]
    public int DurationWeeks { get; init; }

    [Range(typeof(decimal), PlanLimits.MinPriceText, PlanLimits.MaxPriceText, ErrorMessage = PlanMessages.Price)]
    public decimal Price { get; init; }

    [Required(ErrorMessage = PlanMessages.WorkoutsRequired)]
    [MinLength(1, ErrorMessage = PlanMessages.WorkoutsRequired)]
    [MaxLength(PlanLimits.MaxWorkouts, ErrorMessage = PlanMessages.WorkoutsRequired)]
    public List<PlanWorkoutRequest> Workouts { get; init; } = [];
}

public sealed class PlanWorkoutRequest
{
    private string _name = string.Empty;

    public int? Id { get; init; }

    [StringLength(PlanLimits.NameMaxLength, MinimumLength = PlanLimits.NameMinLength, ErrorMessage = PlanMessages.WorkoutName)]
    [Required(ErrorMessage = PlanMessages.WorkoutName)]
    public string Name
    {
        get => _name;
        init => _name = value?.Trim() ?? string.Empty;
    }

    [Required(ErrorMessage = PlanMessages.ExercisesRequired)]
    [MinLength(1, ErrorMessage = PlanMessages.ExercisesRequired)]
    [MaxLength(PlanLimits.MaxExercisesPerWorkout, ErrorMessage = PlanMessages.ExercisesRequired)]
    public List<PlanExerciseRequest> Exercises { get; init; } = [];
}

public sealed class PlanExerciseRequest
{
    public int? Id { get; init; }

    [Range(1, int.MaxValue, ErrorMessage = PlanMessages.ExerciseRequired)]
    public int ExerciseId { get; init; }

    [Required(ErrorMessage = PlanMessages.SetsRequired)]
    [MinLength(1, ErrorMessage = PlanMessages.SetsRequired)]
    [MaxLength(PlanLimits.MaxSetsPerExercise, ErrorMessage = PlanMessages.SetsRequired)]
    public List<PlanSetRequest> Sets { get; init; } = [];
}

public sealed class PlanSetRequest : IValidatableObject
{
    public int? Id { get; init; }

    public Entities.Enums.SetType SetType { get; init; }

    [Range(PlanLimits.MinReps, PlanLimits.MaxReps, ErrorMessage = PlanMessages.Reps)]
    // The lower rep limit; without TargetRepsMax it is the fixed target.
    public int TargetReps { get; init; }

    // The optional upper rep limit. Null means a fixed number of reps.
    [Range(PlanLimits.MinReps, PlanLimits.MaxReps, ErrorMessage = PlanMessages.RepsMax)]
    public int? TargetRepsMax { get; init; }

    [Range(PlanLimits.MinRir, PlanLimits.MaxRir, ErrorMessage = PlanMessages.Rir)]
    public int? TargetRir { get; init; }

    public bool IsUnilateral { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (TargetRepsMax < TargetReps)
        {
            yield return new ValidationResult(PlanMessages.RepsRange, [nameof(TargetRepsMax)]);
        }
    }
}
