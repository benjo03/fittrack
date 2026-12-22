using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace FitTrack.Api.Options;

public sealed class RecommenderOptions
{
    [ConfigurationKeyName("RECOMMENDER_MODEL_DIR")]
    [Required]
    public string ModelDirectory { get; set; } = string.Empty;

    // Absolute, or relative to the folder of the application.
    [ConfigurationKeyName("RECOMMENDER_TRAINING_DATA_PATH")]
    [Required]
    public string TrainingDataPath { get; set; } = string.Empty;

    [ConfigurationKeyName("RECOMMENDER_PHASE2_MIN_DAYS")]
    [Range(1, int.MaxValue)]
    public int Phase2MinDays { get; set; }

    [ConfigurationKeyName("RECOMMENDER_WINDOW_DAYS")]
    [Range(1, int.MaxValue)]
    public int WindowDays { get; set; }
}
