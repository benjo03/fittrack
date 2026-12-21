namespace FitTrack.Api.Constants;

public static class ChatMessages
{
    public const string ContentRequired = "Poruka ne smije biti prazna.";
    public const string ContentLength = "Poruka može imati najviše 2000 znakova.";
    public const string NotAvailable = "Razgovor nije dostupan.";
    public const string NotMember = "Nemate pristup ovom razgovoru.";
    public const string SendOnlyConfirmed = "Poruke se mogu slati samo dok je plan potvrđen.";
    public const string SenderInactive = "Vaš nalog nije aktivan, pa ne možete slati poruke.";

    public const string NewMessageTitle = "Nova poruka";

    public static string NewMessageBody(string senderName) => $"Nova poruka od {senderName}.";
}
