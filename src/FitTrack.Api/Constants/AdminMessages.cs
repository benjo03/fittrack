using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Constants;

// Texts of the admin screens for trainer verification and user management.
public static class AdminMessages
{
    public const string VerificationNotFound = "Zahtjev za verifikaciju nije pronađen.";
    public const string VerificationAlreadyDecided = "Zahtjev je u međuvremenu obrađen. Osvježite listu.";
    public const string CannotDeactivateSelf = "Ne možete deaktivirati vlastiti račun.";
    public const string AlreadyActive = "Korisnički račun je već aktivan.";
    public const string AlreadyInactive = "Korisnički račun je već deaktiviran.";

    public static string VerificationNotPending(TrainerVerificationStatus status) =>
        $"Zahtjev se ne može obraditi jer je već {StatusText(status)}.";

    private static string StatusText(TrainerVerificationStatus status) => status switch
    {
        TrainerVerificationStatus.Pending => "na čekanju",
        TrainerVerificationStatus.Verified => "verifikovan",
        TrainerVerificationStatus.Rejected => "odbijen",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };
}
