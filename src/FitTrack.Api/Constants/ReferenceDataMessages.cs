namespace FitTrack.Api.Constants;

// Texts of one kind of reference data. InUseFormat has one placeholder: the number of records using the item.
public sealed record ReferenceDataTexts(string NotFound, string Duplicate, string InUseFormat);

public static class ReferenceDataMessages
{
    public static readonly ReferenceDataTexts MuscleGroup = new(
        "Mišićna grupa nije pronađena.",
        "Mišićna grupa s tim nazivom već postoji.",
        "Mišićna grupa se ne može obrisati jer se koristi u vježbama (broj vježbi: {0}).");

    public static readonly ReferenceDataTexts EquipmentType = new(
        "Oprema nije pronađena.",
        "Oprema s tim nazivom već postoji.",
        "Oprema se ne može obrisati jer se koristi u vježbama (broj vježbi: {0}).");

    public static readonly ReferenceDataTexts SplitType = new(
        "Tip splita nije pronađen.",
        "Tip splita s tim nazivom već postoji.",
        "Tip splita se ne može obrisati jer se koristi u planovima (broj planova: {0}).");
}
