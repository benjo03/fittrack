namespace FitTrack.Api.Constants;

// Every limit of a health log entry in one place. The calorie floor keeps a missing meal log out of the
// 30-day average that the recommender uses.
public static class HealthLogLimits
{
    public const string MinWeightText = "20";
    public const string MaxWeightText = "500";
    public const int WeightDecimals = 2;
    public const int MinCaloriesKcal = 500;
    public const int MaxCaloriesKcal = 10000;

    // A user east of UTC can already be on the next calendar day, so that day is still accepted.
    public const int MaxDaysAhead = 1;

    public static DateOnly LatestDate(DateTime utcNow) =>
        DateOnly.FromDateTime(utcNow).AddDays(MaxDaysAhead);
}
