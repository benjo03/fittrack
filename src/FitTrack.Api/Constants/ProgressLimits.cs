namespace FitTrack.Api.Constants;

// The periods of the progress charts. A period is a number of weeks, which also bounds the size of a series.
public static class ProgressLimits
{
    public const int DefaultWeeks = 12;
    public const int DaysPerWeek = 7;

    public static readonly IReadOnlyList<int> AllowedWeeks = [4, 12, 26];
}
