using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Recommendations;

namespace FitTrack.Api.Services.Recommender;

// The strongest feature contributions as sentences. A contribution is measured against the average of the training data.
public static class FactorTexts
{
    public static IReadOnlyList<RecommendationFactor> Top(MaintenanceEstimate estimate, RecommenderFeatures features) =>
        estimate.Contributions
            .Select(pair => (pair.Key, Kcal: (int)Math.Round(pair.Value / RecommenderConstants.CalorieStep) * RecommenderConstants.CalorieStep))
            .Where(pair => pair.Kcal != 0)
            .OrderByDescending(pair => Math.Abs(pair.Kcal))
            .ThenBy(pair => pair.Key)
            .Take(RecommenderConstants.TopFactorCount)
            .Select(pair => new RecommendationFactor(
                string.Format(
                    CultureInfo.InvariantCulture,
                    pair.Kcal > 0 ? RecommenderMessages.Raises : RecommenderMessages.Lowers,
                    Subject(pair.Key, features),
                    Math.Abs(pair.Kcal)),
                pair.Kcal))
            .ToList();

    private static string Subject(RecommenderFeature feature, RecommenderFeatures features) => feature switch
    {
        RecommenderFeature.Gender => features.IsMale ? RecommenderMessages.GenderMale : RecommenderMessages.GenderFemale,
        RecommenderFeature.Age => Format(RecommenderMessages.AgeFactor, features.Age.ToString(CultureInfo.InvariantCulture)),
        RecommenderFeature.Height => Format(RecommenderMessages.HeightFactor, features.HeightCm.ToString(CultureInfo.InvariantCulture)),
        RecommenderFeature.Weight => Format(RecommenderMessages.WeightFactor, Number(features.WeightKg, "0.#")),
        RecommenderFeature.Calories => Format(
            RecommenderMessages.CaloriesFactor,
            GoalAdjustment.Round(features.AverageCalories, up: false).ToString(CultureInfo.InvariantCulture)),
        RecommenderFeature.WeightChange => Format(RecommenderMessages.WeightChangeFactor, Number(features.WeeklyWeightChangeKg, "0.0#")),
        RecommenderFeature.Workouts => Format(RecommenderMessages.WorkoutsFactor, Number(features.WorkoutsPerWeek, "0.#")),
        _ => throw new ArgumentOutOfRangeException(nameof(feature)),
    };

    // A comma as the decimal separator, without depending on the cultures of the operating system.
    // A value that rounds to zero is written without a minus sign.
    private static string Number(double value, string format)
    {
        var text = value.ToString(format, CultureInfo.InvariantCulture);
        if (text.StartsWith('-') && text.Trim('-', '0', '.').Length == 0)
        {
            text = text[1..];
        }

        return text.Replace('.', ',');
    }

    private static string Format(string message, string value) => string.Format(CultureInfo.InvariantCulture, message, value);
}
