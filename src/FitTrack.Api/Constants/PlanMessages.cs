namespace FitTrack.Api.Constants;

public static class PlanMessages
{
    public const string NotFound = "Plan nije pronađen.";
    public const string TrainerNotFound = "Trener nije pronađen.";
    public const string NotOwner = "Ovaj plan pripada drugom treneru.";
    public const string TrainerNotVerified = "Samo verifikovani treneri mogu kreirati, mijenjati i objavljivati planove.";
    public const string InUseFormat = "Plan se ne može obrisati jer ima aktivne klijente (broj aktivnih kupovina: {0}).";
    public const string SplitTypeMissing = "Odabrana vrsta splita ne postoji.";
    public const string ExerciseMissing = "Odabrana vježba ne postoji ili vam nije dostupna.";
    public const string UnknownItem = "Stavka ne pripada ovom planu ili je navedena više puta.";
    public const string WorkoutInUseFormat = "Trening „{0}“ se ne može ukloniti jer postoje zapisani treninzi koji ga koriste.";

    public const string NameLength = "Naziv plana mora imati 2 do 100 znakova.";
    public const string DescriptionLength = "Opis može imati najviše 2000 znakova.";
    public const string SplitTypeRequired = "Odaberite vrstu splita.";
    public const string Weeks = "Trajanje mora biti od 1 do 52 sedmice.";
    public const string Price = "Cijena mora biti između 2,00 i 9999,99.";
    public const string WorkoutsRequired = "Plan mora imati od 1 do 7 treninga.";
    public const string WorkoutName = "Naziv treninga mora imati 2 do 100 znakova.";
    public const string ExercisesRequired = "Trening mora imati od 1 do 15 vježbi.";
    public const string ExerciseRequired = "Odaberite vježbu.";
    public const string SetsRequired = "Vježba mora imati od 1 do 10 serija.";
    public const string Reps = "Broj ponavljanja mora biti od 1 do 100.";
    public const string Rir = "RIR mora biti od 0 do 10.";
    public const string RepsMax = "Gornja granica ponavljanja mora biti od 1 do 100.";
    public const string RepsRange = "Gornja granica ne smije biti manja od donje.";

    public const string WeeksRange = "Najmanji broj sedmica ne smije biti veći od najvećeg.";
    public const string PriceRange = "Najmanja cijena ne smije biti veća od najveće.";

    public const string ExerciseIdField = "exerciseId";
    public const string SplitTypeField = "splitTypeId";
    public const string WorkoutsField = "workouts";
}
