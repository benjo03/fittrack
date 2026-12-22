using FitTrack.Api.Constants;

namespace FitTrack.Api.Services.Recommender;

public sealed record DailyEntry(DateOnly Date, double WeightKg, int CaloriesKcal);

public sealed record WindowSummary(double AverageCalories, double LatestWeekWeightKg, double WeeklyWeightChangeKg);

public static class FeatureBuilder
{
    private const int DaysPerWeek = 7;

    // Weeks are counted back from the newest entry. Without entries in two different weeks there is no trend.
    public static WindowSummary? Summarize(IReadOnlyCollection<DailyEntry> entries)
    {
        if (entries.Count == 0)
        {
            return null;
        }

        var newest = entries.Max(entry => entry.Date).DayNumber;
        var weeks = entries
            .GroupBy(entry => (newest - entry.Date.DayNumber) / DaysPerWeek)
            .OrderBy(week => week.Key)
            .Select(week => (Calories: week.Average(entry => entry.CaloriesKcal), Weight: week.Average(entry => entry.WeightKg)))
            .ToList();
        if (weeks.Count < RecommenderConstants.MinWeeksForTrend)
        {
            return null;
        }

        return new WindowSummary(weeks.Average(week => week.Calories), weeks[0].Weight, WeeklySlope(entries));
    }

    // Least squares line of weight over the day number; the slope is in kilograms per week.
    private static double WeeklySlope(IReadOnlyCollection<DailyEntry> entries)
    {
        var meanDay = entries.Average(entry => (double)entry.Date.DayNumber);
        var meanWeight = entries.Average(entry => entry.WeightKg);
        var covariance = entries.Sum(entry => (entry.Date.DayNumber - meanDay) * (entry.WeightKg - meanWeight));
        var variance = entries.Sum(entry => Math.Pow(entry.Date.DayNumber - meanDay, 2));
        return covariance / variance * DaysPerWeek;
    }
}
