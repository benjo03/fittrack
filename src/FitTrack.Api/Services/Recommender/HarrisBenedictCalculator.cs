using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Services.Recommender;

// The Harris-Benedict equation as revised by Roza and Shizgal (1984), times an activity factor.
public static class HarrisBenedictCalculator
{
    public static double BasalRate(Gender gender, double weightKg, int heightCm, int age) =>
        gender == Gender.Male
            ? 88.362 + 13.397 * weightKg + 4.799 * heightCm - 5.677 * age
            : 447.593 + 9.247 * weightKg + 3.098 * heightCm - 4.330 * age;

    public static double ActivityFactor(int workoutsInLastWeek) => workoutsInLastWeek switch
    {
        <= 0 => 1.2,
        <= 2 => 1.375,
        <= 4 => 1.55,
        _ => 1.725,
    };

    public static double Maintenance(Gender gender, double weightKg, int heightCm, int age, int workoutsInLastWeek) =>
        BasalRate(gender, weightKg, heightCm, age) * ActivityFactor(workoutsInLastWeek);
}
