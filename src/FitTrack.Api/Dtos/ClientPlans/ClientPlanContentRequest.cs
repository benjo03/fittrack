using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Plans;

namespace FitTrack.Api.Dtos.ClientPlans;

// The workouts of a client's personal copy. Name, price and duration stay as they were sold.
public sealed class ClientPlanContentRequest
{
    [Required(ErrorMessage = PlanMessages.WorkoutsRequired)]
    [MinLength(1, ErrorMessage = PlanMessages.WorkoutsRequired)]
    [MaxLength(PlanLimits.MaxWorkouts, ErrorMessage = PlanMessages.WorkoutsRequired)]
    public List<PlanWorkoutRequest> Workouts { get; init; } = [];
}
