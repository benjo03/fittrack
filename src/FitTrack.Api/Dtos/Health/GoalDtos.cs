using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Dtos.Health;

public sealed class SetGoalRequest
{
    [Required(ErrorMessage = GoalMessages.GoalInvalid)]
    public GoalType? GoalType { get; init; }

    // Optional and only for Lose and Gain; the weight and the date are given together or not at all.
    [Range(typeof(decimal), HealthLogLimits.MinWeightText, HealthLogLimits.MaxWeightText, ErrorMessage = GoalMessages.TargetWeight, ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? TargetWeightKg { get; init; }

    public DateOnly? TargetDate { get; init; }
}

public sealed record GoalResponse(
    GoalType GoalType,
    bool IsCurrent,
    DateTime CreatedAt,
    decimal? TargetWeightKg,
    DateOnly? TargetDate);
