namespace FitTrack.Api.Constants;

public static class ReportMessages
{
    public const string FromRequired = "Odaberite datum \"Od\".";
    public const string ToRequired = "Odaberite datum \"Do\".";
    public const string DateOrder = "Datum \"Do\" ne može biti prije datuma \"Od\".";
    public const string PeriodTooLong = "Period može biti najviše 24 mjeseca.";
    public const string DateOutOfRange = "Datum mora biti između 01.01.2020. i 31.12.2100.";
    public const string UnknownTrainer = "Odabrani trener ne postoji.";
}
