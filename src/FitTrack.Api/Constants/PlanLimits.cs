namespace FitTrack.Api.Constants;

// Every limit of a plan in one place. The price minimum stays provisional until the payment currency and
// the Stripe minimum are confirmed in step 3.4.
public static class PlanLimits
{
    public const int NameMinLength = 2;
    public const int NameMaxLength = FieldLengths.Name;
    public const int DescriptionMaxLength = FieldLengths.Description;

    public const int MinWeeks = 1;
    public const int MaxWeeks = 52;

    public const string MinPriceText = "2.00";
    public const string MaxPriceText = "9999.99";
    public const decimal MinPrice = 2.00m;
    public const decimal MaxPrice = 9999.99m;

    public const int MaxPersonalPlans = 20;
    public const int MaxWorkouts = 7;
    public const int MaxExercisesPerWorkout = 15;
    public const int MaxSetsPerExercise = 10;

    public const int MinReps = 1;
    public const int MaxReps = 100;
    public const int MinRir = 0;
    public const int MaxRir = 10;

    // The number of decimals of the average rating shown to clients.
    public const int RatingDecimals = 1;
}
