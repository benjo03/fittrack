namespace FitTrack.Api.Constants;

public static class ReportLimits
{
    public const int MaxPeriodMonths = 24;

    // The app does not build a PDF with more rows than this (copied in the Dart ReportValidators).
    public const int MaxRows = 1000;

    // The dates a report accepts, the same range the date pickers offer.
    public static readonly DateOnly EarliestDate = new(2020, 1, 1);
    public static readonly DateOnly LatestDate = new(2100, 12, 31);
}
