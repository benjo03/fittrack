using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Health;

public sealed class HealthLogRequest
{
    [Required(ErrorMessage = HealthLogMessages.DateRequired)]
    public DateOnly? Date { get; init; }

    [Range(typeof(decimal), HealthLogLimits.MinWeightText, HealthLogLimits.MaxWeightText, ErrorMessage = HealthLogMessages.Weight, ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal WeightKg { get; init; }

    [Range(HealthLogLimits.MinCaloriesKcal, HealthLogLimits.MaxCaloriesKcal, ErrorMessage = HealthLogMessages.Calories)]
    public int CaloriesKcal { get; init; }
}

// Both days are included. The list is newest first.
public sealed class HealthLogFilter
{
    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }
}

public sealed record HealthLogResponse(int Id, DateOnly Date, decimal WeightKg, int CaloriesKcal);
