using System.Globalization;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Constants;

// Texts of the ClientPlan flow. Dates use an explicit format because the Worker runs with invariant globalization.
public static class ClientPlanMessages
{
    public const string DateFormat = "dd.MM.yyyy.";

    public const string NotFound = "Zahtjev za plan nije pronađen.";
    public const string ActionForbidden = "Ovu radnju ne možete izvršiti nad ovim planom.";
    public const string ChangedMeanwhile = "Status plana je u međuvremenu promijenjen. Osvježite prikaz i pokušajte ponovo.";
    public const string NotPaid = "Zahtjev nije plaćen, pa ga trener ne može obraditi.";
    public const string PaidMeanwhile = "Plaćanje je u međuvremenu izvršeno. Osvježite prikaz i pokušajte ponovo.";
    public const string ReasonRequired = "Razlog je obavezan.";
    public const string ReasonLength = "Razlog može imati najviše 1000 znakova.";
    public const string ReasonField = "reason";
    public const string RejectOnlyPending = "Odbiti se može samo zahtjev koji čeka odgovor trenera.";
    public const string PlanSourceMissing = "Izvorni plan nije pronađen, pa se kopija plana ne može napraviti.";
    public const string TrainerCancelled = "Trener";
    public const string ClientCancelled = "Klijent";
    public const string AdminCancelled = "Administrator";
    public const string ReviewOnlyCompleted = "Ocijeniti možete samo završen plan.";
    public const string AlreadyReviewed = "Ovaj plan ste već ocijenili.";
    public const string RatingRequired = "Ocjena je obavezna.";
    public const string RatingRange = "Ocjena mora biti od 1 do 5.";
    public const string CommentLength = "Komentar može imati najviše 1000 znakova.";

    public static string StatusLabel(ClientPlanStatus status) => status switch
    {
        ClientPlanStatus.Pending => "na čekanju",
        ClientPlanStatus.Confirmed => "potvrđen",
        ClientPlanStatus.Cancelled => "otkazan",
        ClientPlanStatus.Completed => "završen",
        _ => status.ToString(),
    };

    public static string TransitionNotAllowed(ClientPlanStatus from, ClientPlanStatus to) =>
        $"Status plana se ne može promijeniti iz „{StatusLabel(from)}“ u „{StatusLabel(to)}“.";

    public static string CompleteTooEarly(DateOnly endDate) =>
        $"Plan se može završiti tek nakon {endDate.ToString(DateFormat, CultureInfo.InvariantCulture)}";

    public static string ActorLabel(string role) => role switch
    {
        AppRoles.Trainer => TrainerCancelled,
        AppRoles.Admin => AdminCancelled,
        _ => ClientCancelled,
    };
}
