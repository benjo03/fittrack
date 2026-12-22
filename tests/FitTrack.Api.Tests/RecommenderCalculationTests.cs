using FitTrack.Api.Constants;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Recommender;

namespace FitTrack.Api.Tests;

// The formula, the features and the goal adjustment, with fixed data.
public class RecommenderCalculationTests
{
    private static readonly DateOnly Today = new(2026, 12, 22);

    private static GoalInput Input(
        GoalType? goal = GoalType.Lose,
        double? target = null,
        int? daysAhead = null,
        double weight = 90,
        int age = 30,
        int maintenance = 2800,
        Gender gender = Gender.Male) =>
        new(goal, target, daysAhead is { } days ? Today.AddDays(days) : null, weight, 180, age, gender, maintenance, Today);

    [Theory]
    [InlineData(Gender.Male, 80, 180, 30, 1853.632)]
    [InlineData(Gender.Female, 60, 165, 25, 1405.333)]
    public void Basal_rate_follows_the_revised_formula(Gender gender, double weight, int height, int age, double expected)
    {
        Assert.Equal(expected, HarrisBenedictCalculator.BasalRate(gender, weight, height, age), 3);
    }

    [Theory]
    [InlineData(0, 1.2)]
    [InlineData(1, 1.375)]
    [InlineData(2, 1.375)]
    [InlineData(3, 1.55)]
    [InlineData(4, 1.55)]
    [InlineData(5, 1.725)]
    public void Activity_factor_follows_the_workouts_of_the_last_week(int workouts, double factor)
    {
        Assert.Equal(factor, HarrisBenedictCalculator.ActivityFactor(workouts));
    }

    [Fact]
    public void The_window_is_summarised_by_week_with_a_linear_weight_trend()
    {
        // Losing 0.1 kg a day; the older week ate 2000 kcal, the newer one 2400.
        var entries = Enumerable.Range(0, 14)
            .Select(day => new DailyEntry(Today.AddDays(day - 14), 81.3 - day * 0.1, day < 7 ? 2000 : 2400))
            .ToList();

        var summary = FeatureBuilder.Summarize(entries)!;

        Assert.Equal(2200, summary.AverageCalories, 6);
        Assert.Equal(80.3, summary.LatestWeekWeightKg, 6);
        Assert.Equal(-0.7, summary.WeeklyWeightChangeKg, 6);
    }

    [Fact]
    public void Entries_of_a_single_week_give_no_trend()
    {
        var entries = Enumerable.Range(0, 7).Select(day => new DailyEntry(Today.AddDays(-day), 80, 2000)).ToList();

        Assert.Null(FeatureBuilder.Summarize(entries));
        Assert.Null(FeatureBuilder.Summarize([]));
    }

    [Fact]
    public void A_reachable_target_sets_the_deficit_from_the_days_left()
    {
        // 4 kg in 100 days: 4 x 7700 / 100 = 308 kcal a day.
        var result = GoalAdjustment.Calculate(Input(target: 86, daysAhead: 100));

        Assert.Equal(2500, result.RecommendedCalories);
        Assert.Null(result.RealisticDate);
        Assert.Contains("deficit od 300 kcal", string.Join(' ', result.Notes));
    }

    [Theory]
    [InlineData(GoalType.Lose, 80, 1980, 94)]
    [InlineData(GoalType.Gain, 100, 3350, 140)]
    public void A_target_that_is_too_fast_is_capped_and_gets_a_realistic_date(GoalType goal, double target, int calories, int days)
    {
        // 10 kg in 14 days; the caps are 825 and 550 kcal a day.
        var result = GoalAdjustment.Calculate(Input(goal, target, daysAhead: 14));

        Assert.Equal(calories, result.RecommendedCalories);
        Assert.Equal(Today.AddDays(days), result.RealisticDate);
        Assert.Contains("Ciljni datum nije realan", string.Join(' ', result.Notes));
        Assert.DoesNotContain("..", string.Join(' ', result.Notes));
    }

    [Theory]
    [InlineData(Gender.Male, 1500)]
    [InlineData(Gender.Female, 1200)]
    public void The_calories_never_go_below_the_floor_also_with_the_default(Gender gender, int floor)
    {
        var withDefault = GoalAdjustment.Calculate(Input(maintenance: floor + 200, gender: gender));
        var withTarget = GoalAdjustment.Calculate(Input(target: 80, daysAhead: 30, maintenance: floor + 200, gender: gender));
        var belowFloor = GoalAdjustment.Calculate(Input(GoalType.Maintain, maintenance: floor - 100, gender: gender));

        Assert.Equal(floor, withDefault.RecommendedCalories);
        Assert.Equal(floor, withTarget.RecommendedCalories);
        Assert.Equal(floor, belowFloor.RecommendedCalories);
        Assert.NotNull(withTarget.RealisticDate);
        Assert.Contains($"ispod {floor} kcal", string.Join(' ', withDefault.Notes));
    }

    [Theory]
    [InlineData(GoalType.Lose, 2300)]
    [InlineData(GoalType.Gain, 3100)]
    [InlineData(GoalType.Maintain, 2800)]
    public void Without_a_target_the_default_of_the_goal_is_used(GoalType goal, int calories)
    {
        Assert.Equal(calories, GoalAdjustment.Calculate(Input(goal)).RecommendedCalories);
    }

    [Fact]
    public void Without_a_goal_the_recommendation_is_maintenance_and_says_so()
    {
        var result = GoalAdjustment.Calculate(Input(goal: null));

        Assert.Equal(2800, result.RecommendedCalories);
        Assert.Equal(Unchanged(RecommenderMessages.NoGoal), Assert.Single(result.Notes));
    }

    [Theory]
    [InlineData(0, "Ciljni datum je danas ili je prošao, pa je korištena standardna vrijednost.")]
    [InlineData(-1, "Ciljni datum je prošao, pa je korištena standardna vrijednost.")]
    public void A_date_that_is_today_or_passed_uses_the_default(int daysAhead, string note)
    {
        var result = GoalAdjustment.Calculate(Input(target: 80, daysAhead: daysAhead));

        Assert.Equal(2300, result.RecommendedCalories);
        Assert.Contains(note, result.Notes);
    }

    [Theory]
    [InlineData(GoalType.Lose, 90)]
    [InlineData(GoalType.Gain, 89)]
    public void A_reached_target_gives_maintenance_and_suggests_a_new_goal(GoalType goal, double target)
    {
        var result = GoalAdjustment.Calculate(Input(goal, target, daysAhead: -3));

        Assert.Equal(2800, result.RecommendedCalories);
        Assert.Contains(Unchanged(RecommenderMessages.TargetReached), result.Notes);
    }

    [Theory]
    [InlineData(17, 90, null, RecommenderMessages.UnderAge)]
    [InlineData(30, 59, null, RecommenderMessages.LowBmi)]
    [InlineData(30, 90, 59.0, RecommenderMessages.LowTargetBmi)]
    public void An_unsafe_deficit_is_replaced_by_maintenance(int age, double weight, double? target, string reason)
    {
        var result = GoalAdjustment.Calculate(Input(target: target, daysAhead: target is null ? null : 60, weight: weight, age: age));

        Assert.Equal(2800, result.RecommendedCalories);
        Assert.Null(result.RealisticDate);
        Assert.Equal(Unchanged(reason), Assert.Single(result.Notes));
    }

    [Theory]
    [InlineData(1500)]
    [InlineData(1400)]
    public void A_floor_that_leaves_no_deficit_says_that_the_date_cannot_be_reached(int maintenance)
    {
        var result = GoalAdjustment.Calculate(Input(target: 80, daysAhead: 30, maintenance: maintenance));

        Assert.Equal(1500, result.RecommendedCalories);
        Assert.Null(result.RealisticDate);
        Assert.Contains(RecommenderMessages.UnreachableByDiet, result.Notes);
        Assert.DoesNotContain("deficit od", string.Join(' ', result.Notes));
    }

    [Theory]
    [InlineData(1510, 86, 30, 3080)]
    [InlineData(1600, 80, 700, 770)]
    public void A_floor_that_slows_the_pace_warns_even_for_a_small_deficit(int maintenance, double target, int daysAhead, int daysNeeded)
    {
        var result = GoalAdjustment.Calculate(Input(target: target, daysAhead: daysAhead, maintenance: maintenance));

        Assert.Equal(1500, result.RecommendedCalories);
        Assert.Equal(Today.AddDays(daysNeeded), result.RealisticDate);
        Assert.Contains("Ciljni datum nije realan", string.Join(' ', result.Notes));
    }

    [Fact]
    public void Rounding_alone_is_not_an_unrealistic_date()
    {
        // 4 kg in 101 days is 304.95 kcal a day, recommended as 300.
        var result = GoalAdjustment.Calculate(Input(target: 86, daysAhead: 101));

        Assert.Equal(2500, result.RecommendedCalories);
        Assert.Null(result.RealisticDate);
    }

    [Fact]
    public void An_adult_of_eighteen_gets_the_deficit()
    {
        var result = GoalAdjustment.Calculate(Input(age: 18));

        Assert.Equal(2300, result.RecommendedCalories);
        Assert.DoesNotContain("mlađe od 18", string.Join(' ', result.Notes));
    }

    [Theory]
    [InlineData(GoalType.Lose, 89.9, 700)]
    [InlineData(GoalType.Gain, 90.1, 700)]
    public void A_change_too_small_for_the_daily_calories_is_said(GoalType goal, double target, int daysAhead)
    {
        // 0.1 kg in 700 days is about 1 kcal a day.
        var result = GoalAdjustment.Calculate(Input(goal, target, daysAhead));

        Assert.Equal(2800, result.RecommendedCalories);
        Assert.Null(result.RealisticDate);
        Assert.Equal(RecommenderMessages.TooSmallChange, Assert.Single(result.Notes));
    }

    [Theory]
    [InlineData(null, null, 30, 90, "Cilj još nije odabran, ")]
    [InlineData(GoalType.Maintain, null, 30, 90, "Cilj je održavanje težine, ")]
    [InlineData(GoalType.Lose, null, 30, 90, "Ciljna težina i datum nisu postavljeni. Deficit nije moguć, ")]
    [InlineData(GoalType.Lose, null, 17, 90, "Za mlađe od 18 godina")]
    [InlineData(GoalType.Lose, null, 30, 59, "Vaš indeks tjelesne mase")]
    [InlineData(GoalType.Lose, 59.0, 30, 90, "Ciljna težina značila bi")]
    [InlineData(GoalType.Lose, 90.0, 30, 90, "Ciljna težina je dostignuta, ")]
    public void A_floor_above_maintenance_is_never_called_maintenance(
        GoalType? goal, double? target, int age, double weight, string start)
    {
        var result = GoalAdjustment.Calculate(Input(goal, target, target is null ? null : 60, weight, age, maintenance: 1400));

        Assert.Equal(1500, result.RecommendedCalories);
        var note = Assert.Single(result.Notes);
        Assert.StartsWith(start, note);
        Assert.Contains("a preporuka je najmanji siguran unos od 1500 kcal, viši od procjene održavanja.", note);
        Assert.DoesNotContain("prikazano održavanje", note);
    }

    [Theory]
    [InlineData(0, "Ciljni datum je danas ili je prošao. Deficit nije moguć, ")]
    [InlineData(-1, "Ciljni datum je prošao. Deficit nije moguć, ")]
    public void A_passed_date_with_the_floor_above_maintenance_says_both(int daysAhead, string start)
    {
        var result = GoalAdjustment.Calculate(Input(target: 80, daysAhead: daysAhead, maintenance: 1400));

        Assert.StartsWith(start, Assert.Single(result.Notes));
    }

    [Fact]
    public void A_dated_target_below_the_floor_says_that_the_number_is_above_maintenance()
    {
        var result = GoalAdjustment.Calculate(Input(target: 80, daysAhead: 30, maintenance: 1400));

        Assert.Equal(
            [
                "Preporuka je podignuta na najmanji siguran unos od 1500 kcal, viši od procjene održavanja.",
                RecommenderMessages.UnreachableByDiet,
            ],
            result.Notes);
    }

    [Fact]
    public void Factor_sentences_name_their_own_signal_and_direction()
    {
        var estimate = new MaintenanceEstimate(2800, 2700, new Dictionary<RecommenderFeature, double>
        {
            [RecommenderFeature.Workouts] = 120,
            [RecommenderFeature.Age] = -40,
        });

        var factors = FactorTexts.Top(estimate, new RecommenderFeatures(true, 30, 180, 90, 2500, 0, 4));

        Assert.Equal(
            [
                "Broj treninga sedmično (4) povećava procjenu za 120 kcal.",
                "Dob od 30 godina smanjuje procjenu za 40 kcal.",
            ],
            factors.Select(factor => factor.Text));
    }

    [Theory]
    [InlineData(-0.001, "0,0")]
    [InlineData(-0.0, "0,0")]
    [InlineData(-0.3, "-0,3")]
    public void A_weight_change_is_never_written_as_minus_zero(double change, string written)
    {
        var estimate = new MaintenanceEstimate(2800, 2750, new Dictionary<RecommenderFeature, double>
        {
            [RecommenderFeature.WeightChange] = 50,
        });

        var factor = Assert.Single(FactorTexts.Top(estimate, new RecommenderFeatures(true, 30, 180, 90, 2500, change, 4)));

        Assert.StartsWith($"Promjena težine od {written} kg sedmično", factor.Text);
    }

    private static string Unchanged(string message) => string.Format(message, RecommenderMessages.ShownMaintenance);

    [Fact]
    public void The_safety_rules_do_not_block_a_surplus()
    {
        Assert.Equal(3100, GoalAdjustment.Calculate(Input(GoalType.Gain, age: 17, weight: 55)).RecommendedCalories);
    }
}
