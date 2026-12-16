namespace FitTrack.Api.Constants;

public static class EmailTexts
{
    public const string PasswordResetSubject = "FitTrack: kod za promjenu lozinke";

    public static string PasswordResetBody(string firstName, string code, int expiryMinutes) =>
        $"""
        Pozdrav {firstName},

        Vaš kod za promjenu lozinke je: {code}
        Rok važenja koda u minutama: {expiryMinutes}.

        Ako niste tražili promjenu lozinke, zanemarite ovu poruku.
        """;
}
