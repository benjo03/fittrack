namespace FitTrack.Api.Services.Payments;

// The text a currency code gets in e-mails. The app has its own single label constant on the Dart side.
public static class CurrencyLabels
{
    private const string Bam = "BAM";
    private const string BamLabel = "KM";

    public static string For(string currencyCode)
    {
        var code = currencyCode.ToUpperInvariant();
        return code == Bam ? BamLabel : code;
    }
}
