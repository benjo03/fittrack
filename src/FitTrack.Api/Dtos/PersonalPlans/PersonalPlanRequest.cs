using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Plans;

namespace FitTrack.Api.Dtos.PersonalPlans;

// A client's own plan: the content of a trainer plan without weeks, price or publishing. The nested workouts
// are the same request classes, so ids, order and limits behave exactly as for trainer plans.
public sealed class PersonalPlanRequest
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

    [Required(ErrorMessage = PlanMessages.WorkoutsRequired)]
    [MinLength(1, ErrorMessage = PlanMessages.WorkoutsRequired)]
    [MaxLength(PlanLimits.MaxWorkouts, ErrorMessage = PlanMessages.WorkoutsRequired)]
    public List<PlanWorkoutRequest> Workouts { get; init; } = [];
}
