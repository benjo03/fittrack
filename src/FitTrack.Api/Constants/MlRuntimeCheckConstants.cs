namespace FitTrack.Api.Constants;

public static class MlRuntimeCheckConstants
{
    public const int RowCount = 30;
    public const int TrainingIterations = 200;
    public const int RandomSeed = 1;
    public const float PredictionTolerance = 0.0001f;
    public const float Intercept = 10f;
    public const float CaloriesWeight = 2f;
    public const float WeightTrendWeight = 3f;
    public const float WorkoutsWeight = -1f;
    public const float ProbeCalories = 5f;
    public const float ProbeWeightTrend = 2f;
    public const float ProbeWorkouts = 3f;

    public const string FeaturesColumn = "Features";
    public const string LabelColumn = "Label";
    public const string ScoreColumn = "Score";
    public const string ContributionsColumn = "FeatureContributions";

    public static readonly string[] FeatureNames = ["Calories", "WeightTrend", "Workouts"];
}
