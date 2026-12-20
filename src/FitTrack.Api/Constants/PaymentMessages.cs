namespace FitTrack.Api.Constants;

public static class PaymentMessages
{
    public const string NotFound = "Plaćanje nije pronađeno.";
    public const string PlanNotAvailable = "Plan nije dostupan za kupovinu.";
    public const string AlreadyPaid = "Ovaj plan je već plaćen.";
    public const string AlreadyPurchased = "Već ste kupili ovaj plan.";
    public const string ProviderUnavailable = "Plaćanje trenutno nije dostupno. Pokušajte ponovo kasnije.";
    public const string AmountMismatch = "Plaćeni iznos se ne poklapa s cijenom plana.";
    public const string WebhookNotConfigured = "Webhook plaćanja nije podešen na serveru.";
    public const string WebhookSignatureInvalid = "Potpis webhook zahtjeva nije ispravan.";
    public const string UnpaidPurchaseExpiredReason = "Plaćanje nije završeno u roku od jednog sata.";
    public const string PlanRequired = "Odaberite plan za kupovinu.";
    public const string TransitionNotAllowedFormat = "Status plana se ne može promijeniti iz „{0}“ u „{1}“.";
}
