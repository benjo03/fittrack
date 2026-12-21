namespace FitTrack.Api.Constants;

public static class HealthLogMessages
{
    public const string NotFound = "Unos nije pronađen.";
    public const string DateRequired = "Odaberite datum.";
    public const string DateInFuture = "Datum ne može biti u budućnosti.";
    public const string DateTaken = "Za ovaj datum već postoji unos.";
    public const string Weight = "Težina mora biti između 20 i 500 kg.";
    public const string WeightDecimals = "Težina može imati najviše dvije decimale.";
    public const string Calories = "Kalorije moraju biti između 500 i 10000.";
    public const string HistoryRange = "Datum \"Do\" ne može biti prije datuma \"Od\".";

    public const string DateField = "date";
    public const string WeightField = "weightKg";
    public const string HistoryToField = "to";
}

public static class GoalMessages
{
    public const string GoalInvalid = "Odaberite cilj.";
    public const string ChangedMeanwhile = "Cilj je u međuvremenu promijenjen. Pokušajte ponovo.";
    public const string MaintainNoTarget = "Za održavanje težine nema ciljne težine ni datuma.";
    public const string TargetWeight = "Ciljna težina mora biti između 20 i 500 kg.";
    public const string TargetWeightDecimals = "Ciljna težina može imati najviše dvije decimale.";
    public const string TargetWeightRequired = "Unesite ciljnu težinu uz ciljni datum.";
    public const string TargetDateRequired = "Odaberite ciljni datum uz ciljnu težinu.";
    public const string TargetDateTooSoon = "Ciljni datum mora biti najmanje 7 dana unaprijed.";
    public const string TargetDateTooFar = "Ciljni datum može biti najviše 2 godine unaprijed.";

    // The latest logged weight is part of the text, written with a decimal comma.
    public const string TargetBelowLatest = "Ciljna težina mora biti manja od posljednje unesene težine ({0} kg).";
    public const string TargetAboveLatest = "Ciljna težina mora biti veća od posljednje unesene težine ({0} kg).";

    public const string TargetWeightField = "targetWeightKg";
    public const string TargetDateField = "targetDate";
}
