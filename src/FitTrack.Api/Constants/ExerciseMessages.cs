namespace FitTrack.Api.Constants;

public static class ExerciseMessages
{
    public const string NotFound = "Vježba nije pronađena.";
    public const string DuplicateName = "Vježba s tim nazivom već postoji.";
    public const string DuplicateCustomName = "Već imate vlastitu vježbu s tim nazivom.";
    public const string InWorkoutsFormat = "Vježba se ne može obrisati jer se koristi u treningima (broj treninga: {0}).";
    public const string InUseFormat = "Vježba se ne može obrisati jer se koristi u planovima (broj planova: {0}).";
    public const string MuscleGroupMissing = "Odabrana mišićna grupa ne postoji.";
    public const string EquipmentTypeMissing = "Odabrana oprema ne postoji.";
    public const string MuscleGroupRequired = "Odaberite mišićnu grupu.";
    public const string EquipmentTypeRequired = "Odaberite vrstu opreme.";
    public const string NameLength = "Naziv mora imati 2 do 100 znakova.";
    public const string DescriptionLength = "Opis može imati najviše 2000 znakova.";
    public const string NoImage = "Vježba nema sliku.";
    public const string NotOwner = "Ovu vježbu ne možete mijenjati.";

    public const int NameMinLength = 2;

    public const string NameField = "name";
    public const string MuscleGroupField = "muscleGroupId";
    public const string EquipmentTypeField = "equipmentTypeId";
}

public static class ImageMessages
{
    public const string Required = "Odaberite sliku.";
    public const string Empty = "Slika je prazna.";
    public const string TooLargeFormat = "Slika može imati najviše {0} MB.";
    public const string WrongType = "Slika mora biti PNG, JPEG ili WebP.";
    public const string WrongContent = "Sadržaj datoteke nije ispravna slika (PNG, JPEG ili WebP).";
}
