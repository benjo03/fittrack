namespace FitTrack.Api.Constants;

// The limits and settings of the calorie recommender; the coefficients of the formula are in HarrisBenedictCalculator.
// recommender-dokumentacija.md describes the same values.
public static class RecommenderConstants
{
    public const double KcalPerKg = 7700;
    public const double MaxLossKgPerWeek = 0.75;
    public const double MaxGainKgPerWeek = 0.5;
    public const int MaleCalorieFloor = 1500;
    public const int FemaleCalorieFloor = 1200;
    public const int DefaultDeficitKcal = 500;
    public const int DefaultSurplusKcal = 300;

    public const int AdultAge = 18;
    public const double MinHealthyBmi = 18.5;

    public const double MinPlausibleMaintenance = 1200;
    public const double MaxPlausibleMaintenance = 5000;
    public const int CalorieStep = 10;

    public const int ActivityDays = 7;
    public const int StoreLockTimeoutMilliseconds = 10000;
    public const string StoreLockPrefix = "calorie-recommendation-";
    public const int MinWeeksForTrend = 2;
    public const int TopFactorCount = 3;

    public const int RandomSeed = 220324;
    public const double TestFraction = 0.2;
    public const int TrainingIterations = 200;
    public const float L2Regularization = 0.00001f;
    public const string ModelFilePrefix = "maintenance-";

    public const string MissingGender = "gender";
    public const string MissingDateOfBirth = "dateOfBirth";
    public const string MissingHeight = "heightCm";
}
