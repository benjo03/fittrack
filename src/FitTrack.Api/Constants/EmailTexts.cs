using System.Globalization;

namespace FitTrack.Api.Constants;

// The Worker sends plain text, so user-written text needs no escaping. It is never put into a subject.
// The Worker runs with invariant globalization, so dates are written with an explicit format.
public static class EmailTexts
{
    private const string DateFormat = "dd.MM.yyyy. HH:mm 'UTC'";

    public const string PasswordResetSubject = "FitTrack: kod za promjenu lozinke";
    public const string TrainerVerifiedSubject = "FitTrack: vaš trenerski račun je verifikovan";
    public const string TrainerRejectedSubject = "FitTrack: zahtjev za trenerski račun je odbijen";

    public static string PasswordResetBody(string firstName, string code, int expiryMinutes) =>
        $"""
        Pozdrav {firstName},

        Vaš kod za promjenu lozinke je: {code}
        Rok važenja koda u minutama: {expiryMinutes}.

        Ako niste tražili promjenu lozinke, zanemarite ovu poruku.
        """;

    public static string TrainerVerifiedBody(string firstName, DateTime reviewedAtUtc) =>
        $"""
        Pozdrav {firstName},

        Vaš trenerski račun je verifikovan ({reviewedAtUtc.ToString(DateFormat, CultureInfo.InvariantCulture)}).
        Sada možete kreirati i objavljivati planove treninga.
        """;

    public static string TrainerRejectedBody(string firstName, string reason, DateTime reviewedAtUtc) =>
        $"""
        Pozdrav {firstName},

        Vaš zahtjev za trenerski račun je odbijen ({reviewedAtUtc.ToString(DateFormat, CultureInfo.InvariantCulture)}).

        Razlog:
        {reason}
        """;
}
