namespace FitTrack.Api.Constants;

public static class DashboardConstants
{
    public const int ShortPeriodMonths = 6;
    public const int DefaultPeriodMonths = 12;
    public const int LongPeriodMonths = 24;
    public const int TopTrainerCount = 5;
    public const int CacheSeconds = 60;
    public const string CacheKeyPrefix = "dashboard-";

    public static readonly IReadOnlyList<int> Periods = [ShortPeriodMonths, DefaultPeriodMonths, LongPeriodMonths];
}
