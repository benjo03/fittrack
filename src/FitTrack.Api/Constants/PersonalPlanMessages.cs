namespace FitTrack.Api.Constants;

// Texts of the client's own plans. Field and limit messages of the nested content are shared with PlanMessages.
public static class PersonalPlanMessages
{
    public const string NotFound = "Vlastiti plan nije pronađen.";
    public const string LimitReachedFormat = "Možete imati najviše {0} vlastitih planova. Obrišite jedan da biste dodali novi.";
    public const string InProgressFormat = "Plan se ne može obrisati jer trening „{0}“ iz njega je u toku. Završite ili odbacite taj trening.";
    public const string TryAgain = "Plan se trenutno ne može sačuvati. Pokušajte ponovo.";
}
