namespace FitTrack.Api.Constants;

public static class WorkoutMessages
{
    public const string DefaultName = "Trening";
    public const string NotFound = "Trening nije pronađen.";
    public const string ExerciseNotFound = "Vježba nije pronađena u treningu.";
    public const string SetNotFound = "Serija nije pronađena.";
    public const string PlanWorkoutNotFound = "Trening iz plana nije pronađen.";
    public const string PlanNotActive = "Plan nije aktivan. Trening možete započeti samo iz potvrđenog plana.";
    public const string AlreadyActive = "Već imate aktivan trening. Završite ga ili ga odbacite prije početka novog.";
    public const string NotInProgress = "Trening je već završen ili odbačen i ne može se mijenjati.";
    public const string NoCompletedSet = "Trening bez završene serije ne možete završiti, odbacite ga.";
    public const string LastCompletedSet = "Trening mora imati bar jednu završenu seriju.";
    public const string HistoryRange = "Datum \"Do\" ne može biti prije datuma \"Od\".";
    public const string ExerciseAlreadyAdded = "Vježba je već u treningu.";
    public const string ExerciseUnavailable = "Odabrana vježba ne postoji.";
    public const string ConcurrentChange = "Trening je u međuvremenu promijenjen. Osvježite ga i pokušajte ponovo.";
    public const string RoutineUpdateNotAllowed = "Rutinu možete ažurirati samo za trening iz vlastitog plana.";
    public const string RoutineUpdateNothing = "Nema zamijenjenih vježbi za ažuriranje rutine.";
    public const string OrderMismatch = "Redoslijed mora sadržavati sve vježbe treninga tačno jednom.";

    public const string NameLength = "Naziv treninga mora imati 2 do 100 znakova.";
    public const string ExerciseRequired = "Odaberite vježbu.";
    public const string Weight = "Težina mora biti između 0 i 1000 kg.";
    public const string Reps = "Broj ponavljanja mora biti između 1 i 100.";
    public const string RepsLeft = "Ponavljanja lijevo moraju biti između 1 i 100.";
    public const string RepsRight = "Ponavljanja desno moraju biti između 1 i 100.";
    public const string RepsNotForUnilateral = "Za unilateralnu seriju unose se samo ponavljanja po stranama.";
    public const string SidesOnlyForUnilateral = "Ponavljanja po stranama unose se samo za unilateralnu seriju.";
    public const string Rir = "RIR mora biti između 0 i 10.";
    public const string SetTypeInvalid = "Vrsta serije nije ispravna.";

    public const string EndedAtNotAfterStart = "Vrijeme završetka mora biti poslije početka treninga.";
    public const string EndedAtInFuture = "Vrijeme završetka ne može biti u budućnosti.";
    public const string EndedAtBeforeLastSet = "Vrijeme završetka ne može biti prije posljednje završene serije.";

    public const string EndedAtRequired = "Odaberite vrijeme završetka.";
    public const string EndedAtOnlyCustom = "Vrijeme završetka šalje se samo uz odabrano vrijeme.";
    public const string EndModeInvalid = "Način završetka nije ispravan.";
    public const string EndTimeOnlyCompleted = "Vrijeme završetka možete mijenjati samo za završen trening.";

    public const string ExercisesLimitFormat = "Trening može imati najviše {0} vježbi.";
    public const string SetsLimitFormat = "Vježba može imati najviše {0} serija.";

    public const string EndedAtField = "endedAt";
    public const string HistoryToField = "to";
    public const string ExerciseIdField = "exerciseId";
    public const string ExerciseIdsField = "exerciseIds";
}
