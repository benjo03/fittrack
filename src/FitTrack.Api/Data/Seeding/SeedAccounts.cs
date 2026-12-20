using FitTrack.Api.Constants;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Data.Seeding;

public sealed record SeedAccount(
    string Username,
    string FirstName,
    string LastName,
    string Role,
    Gender Gender,
    DateOnly DateOfBirth,
    int HeightCm,
    string PhoneNumber,
    string? Bio = null,
    TrainerVerificationStatus? Verification = null,
    string? RejectionReason = null,
    bool IsActive = true)
{
    public string Email => $"{Username}@example.com";

    public string ImagePath => $"avatars/{Username}.png";
}

// The demo accounts listed in README.md. Their password is deliberately simple, as the course rules require.
public static class SeedAccounts
{
    public const string Password = "test";

    // The account recorded as the reviewer of the seeded trainer verifications.
    public const string ReviewerUsername = "admin";

    public static readonly IReadOnlyList<SeedAccount> All =
    [
        new("desktop", "Amina", "Hodžić", AppRoles.Admin, Gender.Female, new(1990, 3, 14), 170, "+38761100001"),
        new(ReviewerUsername, "Adnan", "Begić", AppRoles.Admin, Gender.Male, new(1988, 7, 2), 183, "+38761100002"),
        new("mobile", "Lejla", "Kovač", AppRoles.Client, Gender.Female, new(2000, 11, 5), 166, "+38761100003"),
        new("client", "Emir", "Softić", AppRoles.Client, Gender.Male, new(1998, 4, 21), 180, "+38761100004"),
        new("client2", "Selma", "Delić", AppRoles.Client, Gender.Female, new(1996, 9, 30), 168, "+38761100005"),
        new("client3", "Haris", "Mujić", AppRoles.Client, Gender.Male, new(1993, 1, 17), 176, "+38761100006"),
        new("client4", "Nermina", "Alić", AppRoles.Client, Gender.Female, new(1999, 6, 8), 162, "+38761100007", IsActive: false),
        new("trainer", "Tarik", "Imamović", AppRoles.Trainer, Gender.Male, new(1991, 2, 11), 185, "+38761100008",
            "Personalni trener s osam godina iskustva u treningu snage i hipertrofije.",
            TrainerVerificationStatus.Verified),
        new("trainer2", "Ajla", "Hasić", AppRoles.Trainer, Gender.Female, new(1994, 8, 25), 172, "+38761100009",
            "Diplomirana profesorica sporta. Radim s početnicima i rekreativcima.",
            TrainerVerificationStatus.Verified),
        new("trainer_pending", "Kenan", "Šabić", AppRoles.Trainer, Gender.Male, new(1997, 12, 3), 178, "+38761100010",
            "Trener fitnesa s licencom, tri godine rada u teretani.",
            TrainerVerificationStatus.Pending),
        new("trainer_pending2", "Mirza", "Karić", AppRoles.Trainer, Gender.Male, new(1995, 4, 9), 181, "+38761100012",
            "Kondicioni trener, specijalizovan za trening snage i mobilnost.",
            TrainerVerificationStatus.Pending),
        new("trainer_pending3", "Lamija", "Zukić", AppRoles.Trainer, Gender.Female, new(1998, 10, 22), 169, "+38761100013",
            "Instruktorica grupnih treninga i funkcionalnog fitnesa.",
            TrainerVerificationStatus.Pending),
        new("trainer_rejected", "Dino", "Čaušević", AppRoles.Trainer, Gender.Male, new(2001, 5, 19), 174, "+38761100011",
            "Volim trenirati.",
            TrainerVerificationStatus.Rejected,
            "Biografija ne sadrži podatke o iskustvu i kvalifikacijama."),
    ];
}
