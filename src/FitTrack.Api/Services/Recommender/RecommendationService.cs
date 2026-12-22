using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Recommendations;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Options;
using FitTrack.Api.Services.CurrentUser;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Services.Recommender;

public sealed class RecommendationService(
    FitTrackDbContext context,
    ICurrentUserService currentUser,
    IMaintenanceModel model,
    IOptions<RecommenderOptions> options,
    ILogger<RecommendationService> logger) : IRecommendationService
{
    public async Task<RecommendationResponse> GetCurrentAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var profile = await context.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new { user.Gender, user.DateOfBirth, user.HeightCm })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(ErrorMessages.NotFound);

        // The formula covers male and female only; any other stored value counts as not entered.
        var gender = profile.Gender is { } value && Enum.IsDefined(value) ? profile.Gender : null;
        var missing = new List<string>();
        if (gender is null)
        {
            missing.Add(RecommenderConstants.MissingGender);
        }

        if (profile.DateOfBirth is null)
        {
            missing.Add(RecommenderConstants.MissingDateOfBirth);
        }

        if (profile.HeightCm is null)
        {
            missing.Add(RecommenderConstants.MissingHeight);
        }

        if (missing.Count > 0)
        {
            return new RecommendationResponse { Status = RecommendationStatus.ProfileIncomplete, MissingFields = missing };
        }

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var latestWeight = await context.HealthLogs
            .AsNoTracking()
            .Where(log => log.UserId == userId)
            .OrderByDescending(log => log.Date)
            .Select(log => (decimal?)log.WeightKg)
            .FirstOrDefaultAsync(cancellationToken);
        if (latestWeight is null)
        {
            return new RecommendationResponse { Status = RecommendationStatus.NoWeight };
        }

        var person = new Person(gender!.Value, AgeOn(profile.DateOfBirth!.Value, today), profile.HeightCm!.Value, (double)latestWeight.Value);
        var estimate = await EstimateAsync(userId, person, now, cancellationToken);
        var goal = await context.UserGoals
            .AsNoTracking()
            .Where(item => item.UserId == userId && item.IsCurrent)
            .Select(item => new { item.GoalType, item.TargetWeightKg, item.TargetDate })
            .SingleOrDefaultAsync(cancellationToken);
        var result = GoalAdjustment.Calculate(new GoalInput(
            goal?.GoalType,
            (double?)goal?.TargetWeightKg,
            goal?.TargetDate,
            person.WeightKg,
            person.HeightCm,
            person.Age,
            person.Gender,
            estimate.Maintenance,
            today));

        var row = new CalorieRecommendation
        {
            UserId = userId,
            RecommendedCalories = result.RecommendedCalories,
            MaintenanceCalories = estimate.Maintenance,
            GoalType = goal?.GoalType ?? GoalType.Maintain,
            Phase = estimate.Phase,
            Explanation = string.Join(' ', estimate.Notes.Concat(result.Notes)),
            DataPointsUsed = estimate.DataPoints,
            GeneratedAt = now,
        };
        var generatedAt = await StoreIfChangedAsync(row, cancellationToken);

        return new RecommendationResponse
        {
            Status = RecommendationStatus.Ready,
            RecommendedCalories = row.RecommendedCalories,
            MaintenanceCalories = row.MaintenanceCalories,
            GoalType = goal?.GoalType,
            Phase = row.Phase,
            Explanation = row.Explanation,
            Factors = estimate.Factors,
            DataPointsUsed = row.DataPointsUsed,
            RealisticDate = result.RealisticDate,
            GeneratedAt = generatedAt,
        };
    }

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            await GetCurrentAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The calorie recommendation of user {UserId} could not be generated", currentUser.UserId);
        }
    }

    private async Task<Estimate> EstimateAsync(int userId, Person person, DateTime now, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var today = DateOnly.FromDateTime(now);
        var from = today.AddDays(1 - settings.WindowDays);
        var logs = await context.HealthLogs
            .AsNoTracking()
            .Where(log => log.UserId == userId && log.Date >= from && log.Date <= today)
            .Select(log => new { log.Date, log.WeightKg, log.CaloriesKcal })
            .ToListAsync(cancellationToken);
        var windowStart = StartOfDay(from);
        var workoutStarts = await context.WorkoutLogs
            .AsNoTracking()
            .Where(log => log.UserId == userId && log.Status == WorkoutLogStatus.Completed && log.StartedAt >= windowStart)
            .Select(log => log.StartedAt)
            .ToListAsync(cancellationToken);

        var fallback = false;
        if (logs.Count >= settings.Phase2MinDays)
        {
            var entries = logs.Select(log => new DailyEntry(log.Date, (double)log.WeightKg, log.CaloriesKcal)).ToList();
            // Workouts are averaged over the days the entries cover, so a new user is not spread over the whole window.
            var coveredDays = today.DayNumber - logs.Min(log => log.Date).DayNumber + 1;
            coveredDays = Math.Min(Math.Max(coveredDays, settings.Phase2MinDays), settings.WindowDays);
            var coveredStart = StartOfDay(today.AddDays(1 - coveredDays));
            var workoutsPerWeek = workoutStarts.Count(start => start >= coveredStart)
                * (double)RecommenderConstants.ActivityDays / coveredDays;
            if (FromModel(person, entries, workoutsPerWeek) is { } fromModel)
            {
                return fromModel;
            }

            fallback = true;
        }

        var lastWeek = now.AddDays(-RecommenderConstants.ActivityDays);
        var workouts = workoutStarts.Count(start => start >= lastWeek);
        var maintenance = GoalAdjustment.Round(
            HarrisBenedictCalculator.Maintenance(person.Gender, person.WeightKg, person.HeightCm, person.Age, workouts),
            up: false);
        var notes = new List<string> { Format(RecommenderMessages.FormulaPhase, maintenance, workouts) };
        notes.Add(fallback
            ? RecommenderMessages.ModelFallback
            : Format(RecommenderMessages.DaysCollected, settings.WindowDays, logs.Count, settings.Phase2MinDays));
        return new Estimate(maintenance, RecommenderPhase.HarrisBenedict, logs.Count, notes, []);
    }

    // Null when the inputs give no trend, the model cannot run or its answer is not believable.
    private Estimate? FromModel(Person person, IReadOnlyCollection<DailyEntry> entries, double workoutsPerWeek)
    {
        if (FeatureBuilder.Summarize(entries) is not { } summary)
        {
            return null;
        }

        var windowDays = options.Value.WindowDays;
        var features = new RecommenderFeatures(
            person.Gender == Gender.Male,
            person.Age,
            person.HeightCm,
            summary.LatestWeekWeightKg,
            summary.AverageCalories,
            summary.WeeklyWeightChangeKg,
            workoutsPerWeek);

        MaintenanceEstimate prediction;
        try
        {
            prediction = model.Predict(features);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The recommender model could not predict, the formula is used");
            return null;
        }

        if (!(prediction.Maintenance >= RecommenderConstants.MinPlausibleMaintenance
            && prediction.Maintenance <= RecommenderConstants.MaxPlausibleMaintenance))
        {
            logger.LogWarning("The recommender model predicted an implausible maintenance of {Maintenance} kcal", prediction.Maintenance);
            return null;
        }

        var maintenance = GoalAdjustment.Round(prediction.Maintenance, up: false);
        return new Estimate(
            maintenance,
            RecommenderPhase.DataDriven,
            entries.Count,
            [Format(RecommenderMessages.ModelPhase, maintenance, windowDays)],
            FactorTexts.Top(prediction, features));
    }

    private async Task<DateTime> StoreIfChangedAsync(CalorieRecommendation row, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await LockStoreAsync(row.UserId, cancellationToken);
        var latest = await context.CalorieRecommendations
            .AsNoTracking()
            .Where(item => item.UserId == row.UserId)
            .OrderByDescending(item => item.GeneratedAt)
            .ThenByDescending(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (latest is not null
            && latest.RecommendedCalories == row.RecommendedCalories
            && latest.MaintenanceCalories == row.MaintenanceCalories
            && latest.GoalType == row.GoalType
            && latest.Phase == row.Phase
            && latest.Explanation == row.Explanation
            && latest.DataPointsUsed == row.DataPointsUsed)
        {
            return latest.GeneratedAt;
        }

        context.CalorieRecommendations.Add(row);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return row.GeneratedAt;
    }

    // Parallel requests of one user compare and insert one after the other, so they cannot store the same row twice.
    // The lock ends with the transaction. Only SQL Server has it; the in-memory test database does not.
    private async Task LockStoreAsync(int userId, CancellationToken cancellationToken)
    {
        if (!context.Database.IsSqlServer())
        {
            return;
        }

        var resource = RecommenderConstants.StoreLockPrefix + userId.ToString(CultureInfo.InvariantCulture);
        await context.Database.ExecuteSqlAsync(
            $"""
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = {RecommenderConstants.StoreLockTimeoutMilliseconds};
            IF @result < 0 THROW 50000, 'The recommendation lock was not granted.', 1;
            """,
            cancellationToken);
    }

    private static DateTime StartOfDay(DateOnly day) => day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

    private static int AgeOn(DateOnly dateOfBirth, DateOnly day)
    {
        var age = day.Year - dateOfBirth.Year;
        return dateOfBirth.AddYears(age) > day ? age - 1 : age;
    }

    private static string Format(string message, params object[] values) => string.Format(CultureInfo.InvariantCulture, message, values);

    private sealed record Person(Gender Gender, int Age, int HeightCm, double WeightKg);

    private sealed record Estimate(
        int Maintenance,
        RecommenderPhase Phase,
        int DataPoints,
        IReadOnlyList<string> Notes,
        IReadOnlyList<RecommendationFactor> Factors);
}
