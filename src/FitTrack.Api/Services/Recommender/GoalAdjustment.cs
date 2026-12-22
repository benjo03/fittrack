using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Services.Recommender;

public sealed record GoalInput(
    GoalType? GoalType,
    double? TargetWeightKg,
    DateOnly? TargetDate,
    double CurrentWeightKg,
    int HeightCm,
    int Age,
    Gender Gender,
    int MaintenanceCalories,
    DateOnly Today);

public sealed record GoalResult(int RecommendedCalories, IReadOnlyList<string> Notes, DateOnly? RealisticDate);

public static class GoalAdjustment
{
    private const int DaysPerWeek = 7;

    public static GoalResult Calculate(GoalInput input)
    {
        var notes = new List<string>();
        var floor = input.Gender == Gender.Male ? RecommenderConstants.MaleCalorieFloor : RecommenderConstants.FemaleCalorieFloor;
        var aboveMaintenance = input.MaintenanceCalories < floor;
        var (adjustment, targetKg, capped, floorNamed) = Adjustment(input, floor, notes);
        var losing = input.GoalType == GoalType.Lose;

        var unrounded = input.MaintenanceCalories + (losing ? -adjustment : adjustment);
        // Rounding goes towards maintenance, so a capped pace stays capped.
        var recommended = Round(unrounded, losing);
        var floored = recommended < floor;
        recommended = Math.Max(recommended, floor);

        // What the recommended calories really change; the floor can take all of it away.
        var effective = losing ? input.MaintenanceCalories - recommended : recommended - input.MaintenanceCalories;
        if (adjustment > 0 && effective > 0)
        {
            notes.Add(Format(losing ? RecommenderMessages.Deficit : RecommenderMessages.Surplus, effective));
        }
        else if (targetKg is not null && !floored && effective == 0)
        {
            notes.Add(RecommenderMessages.TooSmallChange);
        }

        // The date is checked only when the cap or the floor slowed the pace. Rounding towards maintenance can also
        // miss it by some days, which is not warned about (a known limitation).
        var realisticDate = capped || floored ? RealisticDate(input, targetKg, effective) : null;
        if (realisticDate is { } date)
        {
            notes.Add(Format(RecommenderMessages.UnrealisticDate, date.ToString("dd.MM.yyyy.", CultureInfo.InvariantCulture)));
        }

        if (floored && !floorNamed)
        {
            notes.Add(Format(aboveMaintenance ? RecommenderMessages.FloorAboveMaintenance : RecommenderMessages.Floor, floor));
        }

        if (floored && targetKg is not null && effective <= 0)
        {
            notes.Add(RecommenderMessages.UnreachableByDiet);
        }

        return new GoalResult(recommended, notes, realisticDate);
    }

    // The daily deficit or surplus before the floor, the kilograms still to change when a dated target drives it,
    // whether the safe weekly pace cut it, and whether a note already names a floor above maintenance.
    private static (double Adjustment, double? KgToChange, bool Capped, bool FloorNamed) Adjustment(
        GoalInput input, int floor, List<string> notes)
    {
        var aboveMaintenance = input.MaintenanceCalories < floor;
        var shown = aboveMaintenance ? Format(RecommenderMessages.ShownFloor, floor) : RecommenderMessages.ShownMaintenance;

        (double, double?, bool, bool) Unchanged(string message)
        {
            notes.Add(Format(message, shown));
            return (0, null, false, aboveMaintenance);
        }

        if (input.GoalType is null or GoalType.Maintain)
        {
            return Unchanged(input.GoalType is null ? RecommenderMessages.NoGoal : RecommenderMessages.Maintain);
        }

        var losing = input.GoalType == GoalType.Lose;
        if (losing && UnsafeDeficitReason(input) is { } reason)
        {
            return Unchanged(reason);
        }

        var standard = losing ? RecommenderConstants.DefaultDeficitKcal : RecommenderConstants.DefaultSurplusKcal;

        (double, double?, bool, bool) Default(string why)
        {
            var noDeficit = losing && aboveMaintenance;
            notes.Add(noDeficit
                ? Format(RecommenderMessages.NoDeficitPossible, why, shown)
                : Format(RecommenderMessages.DefaultUsed, why));
            return (standard, null, false, noDeficit);
        }

        if (input.TargetWeightKg is not { } target || input.TargetDate is not { } targetDate)
        {
            return Default(RecommenderMessages.NoTarget);
        }

        if (losing ? input.CurrentWeightKg <= target : input.CurrentWeightKg >= target)
        {
            return Unchanged(RecommenderMessages.TargetReached);
        }

        var daysLeft = targetDate.DayNumber - input.Today.DayNumber;
        if (daysLeft <= 0)
        {
            return Default(daysLeft == 0 ? RecommenderMessages.DateToday : RecommenderMessages.DatePassed);
        }

        var kgToChange = Math.Abs(input.CurrentWeightKg - target);
        var weeklyCap = losing ? RecommenderConstants.MaxLossKgPerWeek : RecommenderConstants.MaxGainKgPerWeek;
        var cap = weeklyCap * RecommenderConstants.KcalPerKg / DaysPerWeek;
        var needed = kgToChange * RecommenderConstants.KcalPerKg / daysLeft;
        return (Math.Min(needed, cap), kgToChange, needed > cap, false);
    }

    private static string? UnsafeDeficitReason(GoalInput input)
    {
        if (input.Age < RecommenderConstants.AdultAge)
        {
            return RecommenderMessages.UnderAge;
        }

        if (BodyMassIndex(input.CurrentWeightKg, input.HeightCm) < RecommenderConstants.MinHealthyBmi)
        {
            return RecommenderMessages.LowBmi;
        }

        return input.TargetWeightKg is { } target && BodyMassIndex(target, input.HeightCm) < RecommenderConstants.MinHealthyBmi
            ? RecommenderMessages.LowTargetBmi
            : null;
    }

    // The date the recommended calories reach the target, when that is after the target date.
    private static DateOnly? RealisticDate(GoalInput input, double? kgToChange, int dailyKcal)
    {
        if (kgToChange is not { } kg || input.TargetDate is not { } targetDate || dailyKcal <= 0)
        {
            return null;
        }

        var daysNeeded = (int)Math.Ceiling(kg * RecommenderConstants.KcalPerKg / dailyKcal);
        var date = input.Today.AddDays(daysNeeded);
        return date > targetDate ? date : null;
    }

    public static double BodyMassIndex(double weightKg, int heightCm) => weightKg / Math.Pow(heightCm / 100.0, 2);

    public static int Round(double kcal, bool up)
    {
        var steps = kcal / RecommenderConstants.CalorieStep;
        return (int)(up ? Math.Ceiling(steps) : Math.Floor(steps)) * RecommenderConstants.CalorieStep;
    }

    private static string Format(string message, params object[] values) => string.Format(CultureInfo.InvariantCulture, message, values);
}
