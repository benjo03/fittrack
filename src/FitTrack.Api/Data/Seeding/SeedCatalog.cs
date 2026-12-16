namespace FitTrack.Api.Data.Seeding;

// ImageKey is the file name in SeedData/Images/exercises, so an image can be replaced without a code change.
public sealed record SeedExercise(string ImageKey, string Name, string MuscleGroup, string Equipment, string Description);

// Reference data and the exercise catalog inserted into an empty database.
public static class SeedCatalog
{
    private const string Chest = "Grudi";
    private const string Back = "Leđa";
    private const string Shoulders = "Ramena";
    private const string Biceps = "Biceps";
    private const string Triceps = "Triceps";
    private const string Forearms = "Podlaktice";
    private const string Quads = "Kvadricepsi";
    private const string Hamstrings = "Zadnja loža";
    private const string Glutes = "Gluteusi";
    private const string Calves = "Listovi";
    private const string Abs = "Trbuh";

    private const string Barbell = "Šipka";
    private const string Dumbbells = "Bučice";
    private const string EzBar = "EZ šipka";
    private const string Cable = "Sajla";
    private const string Machine = "Sprava";
    private const string Smith = "Smith mašina";
    private const string Bodyweight = "Vlastita težina";

    public static readonly IReadOnlyList<string> SplitTypes =
        ["Cijelo tijelo", "Gornji / donji dio", "Push / Pull / Legs", "Bro split", "Arnold split", "Ostalo"];

    public static readonly IReadOnlyList<string> MuscleGroups =
        [Chest, Back, Shoulders, Biceps, Triceps, Forearms, Quads, Hamstrings, Glutes, Calves, Abs];

    public static readonly IReadOnlyList<string> EquipmentTypes =
        [Barbell, Dumbbells, EzBar, Cable, Machine, Smith, Bodyweight, "Girja", "Elastična traka", "Ostalo"];

    public static readonly IReadOnlyList<SeedExercise> Exercises =
    [
        new("barbell-bench-press", "Potisak sa šipkom na ravnoj klupi", Chest, Barbell, "Osnovni potisak za cijele grudi."),
        new("dumbbell-bench-press", "Potisak s bučicama na ravnoj klupi", Chest, Dumbbells, "Potisak s većim opsegom pokreta, svaka ruka radi zasebno."),
        new("incline-dumbbell-press", "Kosi potisak s bučicama", Chest, Dumbbells, "Naglasak na gornji dio grudi."),
        new("smith-incline-press", "Kosi potisak na Smith mašini", Chest, Smith, "Vođeni potisak za gornji dio grudi."),
        new("smith-bench-press", "Potisak na Smith mašini na ravnoj klupi", Chest, Smith, "Vođeni potisak na ravnoj klupi."),
        new("machine-chest-press", "Potisak na spravi za grudi", Chest, Machine, "Stabilan potisak iz sjedećeg položaja."),
        new("hammer-strength-chest-press", "Hammer Strength potisak za grudi", Chest, Machine, "Potisak na polužnoj spravi s neovisnim ručkama."),
        new("incline-machine-press", "Kosi potisak na spravi", Chest, Machine, "Potisak na spravi s naglaskom na gornji dio grudi."),
        new("push-up", "Sklekovi", Chest, Bodyweight, "Potisak vlastitom težinom."),
        new("cable-fly", "Razvlačenje na sajli", Chest, Cable, "Privođenje ruku uz konstantan otpor."),
        new("pec-deck", "Peck deck", Chest, Machine, "Privođenje ruku na spravi."),

        new("deadlift", "Mrtvo dizanje", Back, Barbell, "Dizanje s poda za cijeli stražnji lanac."),
        new("pull-up", "Zgibovi", Back, Bodyweight, "Povlačenje tijela prema šipki."),
        new("lat-pulldown", "Povlačenje na lat spravi", Back, Cable, "Povlačenje prema gornjem dijelu grudi."),
        new("barbell-row", "Veslanje sa šipkom u pretklonu", Back, Barbell, "Veslanje za debljinu srednjeg dijela leđa."),
        new("t-bar-row", "Veslanje na T-šipki", Back, Barbell, "Veslanje s jednim krajem šipke učvršćenim u tlu."),
        new("one-arm-dumbbell-row", "Jednoručno veslanje s bučicom", Back, Dumbbells, "Veslanje jedne strane uz oslonac."),
        new("seated-cable-row", "Veslanje na donjoj sajli", Back, Cable, "Veslanje iz sjedećeg položaja."),
        new("cable-pullover", "Pullover na sajli", Back, Cable, "Povlačenje ispruženim rukama za široki leđni mišić."),
        new("dumbbell-shrug", "Slijeganje ramenima s bučicama", Back, Dumbbells, "Vježba za trapezni mišić."),
        new("barbell-shrug", "Slijeganje ramenima sa šipkom", Back, Barbell, "Vježba za trapezni mišić uz veće opterećenje."),

        new("overhead-press", "Vojnički potisak", Shoulders, Barbell, "Stojeći potisak iznad glave."),
        new("seated-dumbbell-press", "Potisak s bučicama sjedeći", Shoulders, Dumbbells, "Potisak iznad glave uz oslonac za leđa."),
        new("machine-shoulder-press-close", "Potisak za ramena na spravi (uski hvat)", Shoulders, Machine, "Vođeni potisak s naglaskom na prednji dio ramena."),
        new("machine-shoulder-press-wide", "Potisak za ramena na spravi (široki hvat)", Shoulders, Machine, "Vođeni potisak za prednji i bočni dio ramena."),
        new("arnold-press", "Arnold potisak", Shoulders, Dumbbells, "Potisak uz rotaciju podlaktica."),
        new("dumbbell-lateral-raise", "Lateralno odručenje s bučicama", Shoulders, Dumbbells, "Za bočni dio ramena."),
        new("cable-lateral-raise", "Lateralno odručenje na sajli", Shoulders, Cable, "Za bočni dio ramena, uz konstantan otpor."),
        new("dumbbell-front-raise", "Prednje odručenje s bučicama", Shoulders, Dumbbells, "Za prednji dio ramena."),
        new("reverse-pec-deck", "Obrnuti peck deck", Shoulders, Machine, "Za stražnji dio ramena."),
        new("face-pull", "Face pull", Shoulders, Cable, "Povlačenje užeta prema licu za stražnji dio ramena."),

        new("barbell-curl", "Pregib sa šipkom", Biceps, Barbell, "Osnovni pregib za biceps."),
        new("alternating-dumbbell-curl", "Naizmjenični pregib s bučicama", Biceps, Dumbbells, "Ruka po ruka, uz rotaciju šake."),
        new("hammer-curl", "Čekić pregib", Biceps, Dumbbells, "Neutralan hvat s naglaskom na brahijalis."),
        new("preacher-curl", "Pregib na Scott klupi", Biceps, EzBar, "Nadlaktice su oslonjene ispred tijela, s ramenom u fleksiji."),
        new("cable-curl", "Pregib na donjoj sajli", Biceps, Cable, "Pregib uz konstantan otpor."),
        new("incline-dumbbell-curl", "Pregib na kosoj klupi s bučicama (recline curl)", Biceps, Dumbbells, "Ruke su iza tijela, pa je biceps istegnut."),
        new("bayesian-curl", "Bayesian pregib na sajli", Biceps, Cable, "Ruka je iza tijela, pa je biceps istegnut uz otpor sajle."),

        new("triceps-pushdown", "Ekstenzija na gornjoj sajli (pushdown)", Triceps, Cable, "Relativno više opterećuje lateralnu i medijalnu glavu tricepsa."),
        new("overhead-cable-extension", "Ekstenzija iznad glave na sajli", Triceps, Cable, "Ruka iznad glave isteže dugu glavu, na koju je vježba usmjerena."),
        new("jm-press", "JM press", Triceps, Barbell, "Spoj potiska uskim hvatom i ležeće ekstenzije."),
        new("lying-ez-bar-press", "Potisak sa EZ šipkom ležeći", Triceps, EzBar, "Ležeća vježba za triceps s EZ šipkom."),
        new("dip", "Propadanja na razboju", Triceps, Bodyweight, "Potisak vlastitom težinom na razboju."),

        new("wrist-curl", "Pregib zapešća sa šipkom", Forearms, Barbell, "Za pregibače podlaktice."),
        new("reverse-wrist-curl", "Obrnuti pregib zapešća", Forearms, Barbell, "Za opružače podlaktice."),

        new("barbell-squat", "Čučanj sa šipkom", Quads, Barbell, "Osnovna vježba za noge."),
        new("smith-squat", "Čučanj na Smith mašini", Quads, Smith, "Vođeni čučanj."),
        new("hack-squat", "Hack čučanj", Quads, Machine, "Vođeni čučanj uz oslonac za leđa."),
        new("pendulum-squat", "Pendulum čučanj", Quads, Machine, "Čučanj po lučnoj putanji na spravi."),
        new("leg-press", "Nožni potisak", Quads, Machine, "Potisak nogama na spravi."),
        new("leg-extension", "Nožna ekstenzija", Quads, Machine, "Opružanje koljena."),
        new("belt-squat", "Belt squat", Quads, Machine, "Čučanj s opterećenjem na pojasu, bez pritiska na kičmu."),

        new("stiff-leg-deadlift", "Stiff leg mrtvo dizanje", Hamstrings, Barbell, "Pregib u kuku s gotovo ispruženim nogama."),
        new("lying-leg-curl", "Ležeća nožna fleksija", Hamstrings, Machine, "Pregib koljena u ležećem položaju."),
        new("seated-leg-curl", "Sjedeća nožna fleksija", Hamstrings, Machine, "Pregib koljena u sjedećem položaju."),
        new("nordic-curl", "Nordijski pregib", Hamstrings, Bodyweight, "Kontrolisano spuštanje trupa iz klečećeg položaja."),

        new("hip-thrust", "Hip thrust sa šipkom", Glutes, Barbell, "Podizanje kukova uz oslonac za gornji dio leđa."),
        new("romanian-deadlift", "Rumunsko mrtvo dizanje", Glutes, Barbell, "Pregib u kuku uz blago savijena koljena."),
        new("hip-abduction-machine", "Abduktorska sprava", Glutes, Machine, "Razmicanje nogu za bočni dio gluteusa."),
        new("bulgarian-split-squat", "Bugarski čučanj", Glutes, Dumbbells, "Čučanj na jednoj nozi sa zadnjom nogom na klupi."),
        new("cable-kickback", "Zanoženje na sajli", Glutes, Cable, "Opružanje kuka jedne noge."),

        new("standing-calf-raise", "Stojeće podizanje na prste", Calves, Machine, "Naglasak na gastroknemius."),
        new("seated-calf-raise", "Sjedeće podizanje na prste", Calves, Machine, "Naglasak na soleus."),

        new("floor-crunch", "Trbušnjaci na podu", Abs, Bodyweight, "Kratki pregib trupa."),
        new("hanging-leg-raise", "Podizanje nogu u visu", Abs, Bodyweight, "Podizanje nogu s naglaskom na donji dio trbuha."),
        new("cable-crunch", "Trbušnjaci na sajli", Abs, Cable, "Pregib trupa uz dodatno opterećenje."),
        new("dumbbell-side-bend", "Savijanje trupa u stranu", Abs, Dumbbells, "Za kose trbušne mišiće."),
    ];
}
