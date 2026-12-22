namespace FitTrack.Api.Services.Recommender;

// The inputs of the model, in the order of the columns of the training file.
public sealed record RecommenderFeatures(
    bool IsMale,
    int Age,
    int HeightCm,
    double WeightKg,
    double AverageCalories,
    double WeeklyWeightChangeKg,
    double WorkoutsPerWeek);
