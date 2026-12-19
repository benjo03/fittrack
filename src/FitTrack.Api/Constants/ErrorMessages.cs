namespace FitTrack.Api.Constants;

// Fallback texts shown to the user when an error has no more specific message.
public static class ErrorMessages
{
    public const string BadRequest = "Neispravan zahtjev.";
    public const string Unauthorized = "Niste prijavljeni.";
    public const string Forbidden = "Nemate pravo na ovu radnju.";
    public const string NotFound = "Traženi resurs nije pronađen.";
    public const string Conflict = "Zahtjev je u sukobu s trenutnim stanjem.";
    public const string PayloadTooLarge = "Zahtjev je prevelik.";
    public const string Unexpected = "Došlo je do neočekivane greške. Pokušajte ponovo kasnije.";

    public static string ForStatus(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => BadRequest,
        StatusCodes.Status401Unauthorized => Unauthorized,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status404NotFound => NotFound,
        StatusCodes.Status409Conflict => Conflict,
        StatusCodes.Status413PayloadTooLarge => PayloadTooLarge,
        _ => Unexpected,
    };
}
