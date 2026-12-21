namespace FitTrack.Api.Constants;

public static class NewsMessages
{
    public const string NotFound = "Vijest nije pronađena.";
    public const string NoImage = "Vijest nema sliku.";
    public const string TitleRequired = "Naslov je obavezan.";
    public const string TitleLength = "Naslov može imati najviše 200 znakova.";
    public const string ContentRequired = "Tekst je obavezan.";
    public const string ContentLength = "Tekst može imati najviše 10000 znakova.";
    public const string PublishedAtRequired = "Odaberite datum i vrijeme objave.";

    public const string TitleField = "title";
    public const string ContentField = "content";
    public const string PublishedAtField = "publishedAt";

    // The list shows only the start of the text; the full text comes with the details call.
    public const int ExcerptLength = 160;
    public const string ExcerptSuffix = "…";
}
