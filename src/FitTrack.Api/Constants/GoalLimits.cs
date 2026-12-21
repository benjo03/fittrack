namespace FitTrack.Api.Constants;

// The target date of a goal: far enough ahead to be a plan, near enough to be a promise. The weight limits
// are the ones of a health log entry (HealthLogLimits).
public static class GoalLimits
{
    public const int MinDaysAhead = 7;
    public const int MaxYearsAhead = 2;

    public static DateOnly EarliestTargetDate(DateTime utcNow) =>
        DateOnly.FromDateTime(utcNow).AddDays(MinDaysAhead);

    // A user east of UTC can already be on the next calendar day, so that day is allowed on top (as for a
    // health log entry).
    public static DateOnly LatestTargetDate(DateTime utcNow) =>
        DateOnly.FromDateTime(utcNow).AddDays(HealthLogLimits.MaxDaysAhead).AddYears(MaxYearsAhead);
}
