namespace FitTrack.Api.Services.Recommender;

public enum RecommenderFeature
{
    Gender,
    Age,
    Height,
    Weight,
    Calories,
    WeightChange,
    Workouts,
}

// Contributions plus bias equal the maintenance estimate.
public sealed record MaintenanceEstimate(double Maintenance, double Bias, IReadOnlyDictionary<RecommenderFeature, double> Contributions);

public interface IMaintenanceModel
{
    // Loads the saved model, or trains and saves it when there is none for the current training file.
    void EnsureReady();

    MaintenanceEstimate Predict(RecommenderFeatures features);
}
