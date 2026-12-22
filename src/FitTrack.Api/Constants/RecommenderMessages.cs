namespace FitTrack.Api.Constants;

public static class RecommenderMessages
{
    public const string FormulaPhase = "Procjena održavanja ({0} kcal) izračunata je Harris-Benedict formulom iz spola, godina, visine, težine i broja treninga u zadnjih 7 dana ({1}).";
    public const string ModelPhase = "Procjena održavanja ({0} kcal) dolazi iz modela koji koristi vaše unose iz zadnjih {1} dana: prosječne kalorije, težinu, promjenu težine i treninge, te spol, godine i visinu. Utjecaj pojedinog faktora računa se u odnosu na prosjek podataka za treniranje.";
    public const string DaysCollected = "Broj dana s unosom u zadnjih {0} dana: {1}. Model se koristi od {2} dana.";
    public const string ModelFallback = "Model iz vaših unosa nije mogao dati pouzdanu procjenu, pa je korištena formula.";

    // The last part of the sentences that leave the maintenance estimate unchanged.
    public const string ShownMaintenance = "pa je prikazano održavanje";
    public const string ShownFloor = "a preporuka je najmanji siguran unos od {0} kcal, viši od procjene održavanja";

    public const string NoGoal = "Cilj još nije odabran, {0}.";
    public const string Maintain = "Cilj je održavanje težine, {0}.";
    public const string UnderAge = "Za mlađe od 18 godina ne preporučujemo kalorijski deficit, {0}.";
    public const string LowBmi = "Vaš indeks tjelesne mase je ispod 18,5 i zato ne preporučujemo deficit, {0}.";
    public const string LowTargetBmi = "Ciljna težina značila bi indeks tjelesne mase ispod 18,5 i zato ne preporučujemo deficit, {0}.";
    public const string TargetReached = "Ciljna težina je dostignuta, {0}. Razmislite o promjeni cilja.";
    public const string Deficit = "Za cilj smanjenja težine preporučen je deficit od {0} kcal dnevno.";
    public const string Surplus = "Za cilj povećanja težine preporučen je suficit od {0} kcal dnevno.";
    public const string TooSmallChange = "Potrebna promjena premala je da bi se vidjela u dnevnim kalorijama.";

    // Why the default of the goal is used.
    public const string NoTarget = "Ciljna težina i datum nisu postavljeni";
    public const string DatePassed = "Ciljni datum je prošao";
    public const string DateToday = "Ciljni datum je danas ili je prošao";
    public const string DefaultUsed = "{0}, pa je korištena standardna vrijednost.";
    public const string NoDeficitPossible = "{0}. Deficit nije moguć, {1}.";

    public const string UnrealisticDate = "Ciljni datum nije realan uz siguran tempo. Realniji datum je {0}";
    public const string Floor = "Preporuka ne ide ispod {0} kcal dnevno.";
    public const string FloorAboveMaintenance = "Preporuka je podignuta na najmanji siguran unos od {0} kcal, viši od procjene održavanja.";
    public const string UnreachableByDiet = "Ciljni datum nije realan: uz najmanji siguran unos se ciljna težina ne može dostići samo ishranom.";

    public const string GenderMale = "Muški spol";
    public const string GenderFemale = "Ženski spol";
    public const string AgeFactor = "Dob od {0} godina";
    public const string HeightFactor = "Visina od {0} cm";
    public const string WeightFactor = "Težina od {0} kg";
    public const string CaloriesFactor = "Prosječni unos od {0} kcal";
    public const string WeightChangeFactor = "Promjena težine od {0} kg sedmično";
    public const string WorkoutsFactor = "Broj treninga sedmično ({0})";
    public const string Raises = "{0} povećava procjenu za {1} kcal.";
    public const string Lowers = "{0} smanjuje procjenu za {1} kcal.";
}
