using System.Globalization;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Constants;

// Texts of the notifications. Dates use an explicit format because they never depend on the server culture.
public static class NotificationMessages
{
    public const string NotFound = "Obavijest nije pronađena.";

    public const string PlanPurchasedTitle = "Novi zahtjev za plan";
    public const string PlanConfirmedTitle = "Plan je potvrđen";
    public const string PlanRejectedTitle = "Zahtjev je odbijen";
    public const string PlanCancelledTitle = "Plan je otkazan";
    public const string PaymentCompletedTitle = "Plaćanje je uspješno";
    public const string PaymentRefundedTitle = "Novac je vraćen";
    public const string VerificationApprovedTitle = "Profil je verifikovan";
    public const string VerificationRejectedTitle = "Verifikacija je odbijena";
    public const string PersonalRecordTitle = "Novi lični rekord";
    public const string TrainerAwaitsVerificationTitle = "Novi trener čeka verifikaciju.";
    public const string VerificationApprovedBody = "Vaš profil trenera je verifikovan. Sada možete prodavati planove.";

    public static string PlanPurchasedBody(string clientName, string planName) =>
        $"Zahtjev za plan „{planName}“ je plaćen (klijent: {clientName}) i čeka vaš odgovor.";

    public static string PaymentCompletedBody(string planName) =>
        $"Plaćanje plana „{planName}“ je uspješno. Trener će uskoro odgovoriti na zahtjev.";

    public static string PlanConfirmedBody(string planName, DateOnly startDate, DateOnly endDate) =>
        $"Trener je potvrdio plan „{planName}“. Trajanje: {Format(startDate)} - {Format(endDate)}.";

    public static string PlanRejectedBody(string planName, string reason) =>
        $"Trener je odbio zahtjev za plan „{planName}“. Razlog: {reason}";

    public static string PlanCancelledBody(string planName, string byWhom, string reason) =>
        $"{byWhom} je otkazao plan „{planName}“. Razlog: {reason}";

    public static string PaymentRefundedBody(string planName, string refundText) =>
        $"Za plan „{planName}“ vraćeno vam je {refundText}.";

    public static string TrainerAwaitsVerificationBody(string trainerName) =>
        $"Trener {trainerName} se registrovao i čeka verifikaciju.";

    public static string VerificationRejectedBody(string reason) =>
        $"Vaš zahtjev za verifikaciju je odbijen. Razlog: {reason}";

    // At most MaxRecordExercisesInBody exercises are named, so the text always fits its column.
    public static string PersonalRecordBody(IReadOnlyList<(string ExerciseName, IReadOnlyList<RecordType> Types)> exercises)
    {
        var named = string.Join(", ", exercises
            .Take(NotificationConstants.MaxRecordExercisesInBody)
            .Select(exercise => $"{exercise.ExerciseName} ({string.Join(", ", exercise.Types.Select(RecordName))})"));
        var others = exercises.Count - NotificationConstants.MaxRecordExercisesInBody;
        return others > 0 ? $"Oboreni rekordi: {named} i još {others}." : $"Oboreni rekordi: {named}.";
    }

    private static string RecordName(RecordType type) => type switch
    {
        RecordType.Weight => "težina",
        RecordType.Reps => "ponavljanja",
        RecordType.Volume => "volumen",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    private static string Format(DateOnly date) => date.ToString(ClientPlanMessages.DateFormat, CultureInfo.InvariantCulture);
}
