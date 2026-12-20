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
    public const string PaymentReceiptSubject = "FitTrack: potvrda o plaćanju";
    public const string PlanAcceptedSubject = "FitTrack: trener je prihvatio vaš zahtjev";
    public const string PlanRejectedSubject = "FitTrack: trener je odbio vaš zahtjev";
    public const string PlanCancelledSubject = "FitTrack: plan je otkazan";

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

    public static string PlanAcceptedBody(string firstName, string planName, string startDate, string endDate) =>
        $"""
        Pozdrav {firstName},

        Trener je prihvatio vaš zahtjev za plan „{planName}“.
        Plan traje od {startDate} do {endDate}.
        Vaša kopija plana je spremna u aplikaciji.
        """;

    public static string PlanCancelledClientBody(
        string firstName,
        string planName,
        string byWhom,
        string reason,
        bool rejected,
        string? refundText)
    {
        var action = rejected ? "odbijen" : "otkazan";
        var refundLine = refundText is null
            ? "Plaćanje nije bilo izvršeno, pa povrat novca nije potreban."
            : $"Vraćen vam je cijeli uplaćeni iznos: {refundText}. Povrat se na računu pojavljuje u roku od nekoliko radnih dana.";

        return $"""
            Pozdrav {firstName},

            Plan „{planName}“ je {action}. Radnju je izvršio: {byWhom}.

            Razlog:
            {reason}

            {refundLine}
            """;
    }

    public static string PlanCancelledTrainerBody(string firstName, string planName, string clientName, string byWhom, string reason) =>
        $"""
        Pozdrav {firstName},

        Plan „{planName}“ klijenta {clientName} je otkazan. Radnju je izvršio: {byWhom}.

        Razlog:
        {reason}
        """;

    public static string PaymentReceiptBody(string firstName, string planName, decimal amount, string currencyLabel, DateTime paidAtUtc) =>
        $"""
        Pozdrav {firstName},

        Primili smo vaše plaćanje ({paidAtUtc.ToString(DateFormat, CultureInfo.InvariantCulture)}).

        Plan: {planName}
        Iznos: {amount.ToString("0.00", CultureInfo.InvariantCulture)} {currencyLabel}

        Trener će uskoro pregledati vaš zahtjev.
        """;
}
