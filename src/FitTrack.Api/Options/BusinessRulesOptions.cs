using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace FitTrack.Api.Options;

public sealed class BusinessRulesOptions
{
    [ConfigurationKeyName("PASSWORD_RESET_CODE_EXPIRY_MINUTES")]
    [Range(1, int.MaxValue)]
    public int PasswordResetCodeExpiryMinutes { get; set; }

    [ConfigurationKeyName("WORKOUT_FORGOTTEN_THRESHOLD_MINUTES")]
    [Range(1, int.MaxValue)]
    public int WorkoutForgottenThresholdMinutes { get; set; }

    [ConfigurationKeyName("RECOMMENDER_PHASE2_MIN_DAYS")]
    [Range(1, int.MaxValue)]
    public int RecommenderPhase2MinDays { get; set; }

    [ConfigurationKeyName("RECOMMENDER_WINDOW_DAYS")]
    [Range(1, int.MaxValue)]
    public int RecommenderWindowDays { get; set; }
}
