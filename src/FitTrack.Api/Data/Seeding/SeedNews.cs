namespace FitTrack.Api.Data.Seeding;

public sealed record SeedNewsItem(string Key, string Title, string Content, int DaysAgo)
{
    public string ImagePath => $"news/{Key}.png";
}

// Sample news for the demo. They are matched by title, so an item the Admin renamed or deleted
// is added again at the next start only if its original title is free.
public static class SeedNews
{
    // The account recorded as the author of the sample news.
    public const string AuthorUsername = SeedAccounts.ReviewerUsername;

    public static readonly IReadOnlyList<SeedNewsItem> All =
    [
        new("welcome", "Dobrodošli u FitTrack",
            "FitTrack povezuje vaše treninge, praćenje težine i kalorija s personalnim trenerima.\n\n" +
            "Pregledajte plan treninga koje su objavili verifikovani treneri, kupite onaj koji vam odgovara i pratite napredak iz sedmice u sedmicu. " +
            "Ako imate pitanje, trener vam je na raspolaganju kroz poruke unutar aplikacije.",
            2),
        new("new-plans", "Novi planovi naših trenera",
            "Ove sedmice u katalogu su dostupni novi planovi za trening snage i hipertrofiju.\n\n" +
            "Svaki plan prikazuje trajanje, broj treninga u sedmici i vježbe po danima. " +
            "Cijena je navedena u konvertibilnim markama, a plaćanje se potvrđuje odmah nakon uspješne uplate.",
            9),
        new("beginner-tips", "Savjeti za početnike: kako početi trenirati",
            "Počnite s dva do tri treninga sedmično i dajte tijelu vremena za oporavak.\n\n" +
            "Naučite pravilnu tehniku prije nego što povećate opterećenje, zapisujte svaki trening i pratite napredak. " +
            "Dobar san i dovoljno proteina važni su koliko i sam trening.",
            20),
    ];
}
