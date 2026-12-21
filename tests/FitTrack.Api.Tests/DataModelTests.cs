using FitTrack.Api.Data;
using FitTrack.Api.Data.Configurations;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace FitTrack.Api.Tests;

public class DataModelTests
{
    // The context is only used to build the model; no connection to SQL Server is ever opened.
    private static FitTrackDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<FitTrackDbContext>()
            .UseSqlServer("Server=model-only;Database=model-only")
            .Options;
        return new FitTrackDbContext(options);
    }

    private static IModel DesignTimeModel(FitTrackDbContext context) =>
        ((IInfrastructure<IServiceProvider>)context).Instance
            .GetService(typeof(IDesignTimeModel)) is IDesignTimeModel designTimeModel
            ? designTimeModel.Model
            : throw new InvalidOperationException("Design-time model is not available.");

    private static IEntityType Entity<T>(IModel model) =>
        model.FindEntityType(typeof(T)) ?? throw new InvalidOperationException($"{typeof(T).Name} is not mapped.");

    [Fact]
    public void Model_maps_26_tables_and_none_is_named_Set()
    {
        using var context = CreateContext();
        var model = DesignTimeModel(context);

        var tables = model.GetEntityTypes().Select(entityType => entityType.GetTableName()).ToList();

        Assert.Equal(26, tables.Count);
        Assert.Contains("WorkoutLogStatusChanges", tables);
        Assert.DoesNotContain("Set", tables);
        Assert.Contains("WorkoutSets", tables);
        Assert.Contains("Notifications", tables);
    }

    [Fact]
    public void Only_the_plan_and_workout_children_cascade_on_delete()
    {
        using var context = CreateContext();
        var model = DesignTimeModel(context);

        var cascades = model.GetEntityTypes()
            .SelectMany(entityType => entityType.GetForeignKeys())
            .Where(foreignKey => foreignKey.DeleteBehavior == DeleteBehavior.Cascade)
            .Select(foreignKey => $"{foreignKey.DeclaringEntityType.ClrType.Name}->{foreignKey.PrincipalEntityType.ClrType.Name}")
            .OrderBy(name => name)
            .ToList();

        Assert.Equal(
            new[]
            {
                "PlanExercise->PlanWorkout",
                "PlanExerciseSet->PlanExercise",
                "PlanWorkout->Plan",
                "WorkoutLogExercise->WorkoutLog",
                "WorkoutSet->WorkoutLogExercise",
            },
            cascades);
    }

    [Fact]
    public void Every_foreign_key_is_restrict_or_a_cascade_except_the_one_set_null_of_the_workout_log()
    {
        using var context = CreateContext();
        var model = DesignTimeModel(context);

        var other = model.GetEntityTypes()
            .SelectMany(entityType => entityType.GetForeignKeys())
            .Where(foreignKey => foreignKey.DeleteBehavior is not (DeleteBehavior.Restrict or DeleteBehavior.Cascade))
            .Select(foreignKey => $"{foreignKey.DeclaringEntityType.ClrType.Name}->{foreignKey.PrincipalEntityType.ClrType.Name} {foreignKey.DeleteBehavior}")
            .ToList();

        Assert.Equal(new[] { "WorkoutLogExercise->PlanExercise SetNull" }, other);
    }

    [Fact]
    public void Every_string_column_has_a_max_length_and_every_enum_is_stored_as_int()
    {
        using var context = CreateContext();
        var model = DesignTimeModel(context);

        var properties = model.GetEntityTypes().SelectMany(entityType => entityType.GetProperties()).ToList();

        Assert.All(properties.Where(property => property.ClrType == typeof(string)), property =>
            Assert.True(property.GetMaxLength() is not null, $"{property.DeclaringType.Name}.{property.Name} has no max length"));
        Assert.All(properties.Where(property => (Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType).IsEnum), property =>
            Assert.Equal("int", property.GetColumnType()));
    }

    [Fact]
    public void Filtered_unique_indexes_are_built_from_enum_values()
    {
        using var context = CreateContext();
        var model = DesignTimeModel(context);

        string? FilterOf<T>(string indexName) =>
            Entity<T>(model).GetIndexes().Single(index => index.GetDatabaseName() == indexName).GetFilter();

        Assert.Equal("[Status] IN (0, 1)", FilterOf<ClientPlan>("IX_ClientPlans_ClientId_PlanId"));
        Assert.Equal("[Status] = 0", FilterOf<WorkoutLog>("IX_WorkoutLogs_UserId"));
        Assert.Equal("[Status] = 0", FilterOf<TrainerVerification>("UX_TrainerVerifications_TrainerId_Pending"));
        Assert.Equal("[IsCurrent] = 1", FilterOf<UserGoal>("IX_UserGoals_UserId"));
        Assert.Equal("[ExternalPaymentId] IS NOT NULL", FilterOf<Payment>("IX_Payments_ExternalPaymentId"));
        Assert.Equal("[Status] IN (0, 1)", FilterOf<Payment>("UX_Payments_ClientPlanId_Open"));
    }

    [Fact]
    public void Trainer_verification_has_a_plain_and_a_pending_only_unique_index_on_trainer()
    {
        using var context = CreateContext();
        var model = DesignTimeModel(context);

        var indexes = Entity<TrainerVerification>(model).GetIndexes()
            .Where(index => index.Properties.Single().Name == nameof(TrainerVerification.TrainerId))
            .ToList();

        Assert.Contains(indexes, index => !index.IsUnique && index.GetFilter() is null);
        Assert.Contains(indexes, index => index.IsUnique && index.GetFilter() is not null);
    }

    [Fact]
    public void Unique_indexes_exist_for_the_documented_columns()
    {
        using var context = CreateContext();
        var model = DesignTimeModel(context);

        bool HasUnique<T>(params string[] columns) =>
            Entity<T>(model).GetIndexes().Any(index =>
                index.IsUnique && index.Properties.Select(property => property.Name).SequenceEqual(columns));

        Assert.True(HasUnique<User>(nameof(User.Username)));
        Assert.True(HasUnique<User>(nameof(User.Email)));
        Assert.True(HasUnique<HealthLog>(nameof(HealthLog.UserId), nameof(HealthLog.Date)));
        Assert.True(HasUnique<Review>(nameof(Review.ClientPlanId)));
    }

    [Fact]
    public void The_payment_status_is_a_concurrency_token_so_a_payment_completes_only_once()
    {
        using var context = CreateContext();
        var model = DesignTimeModel(context);

        Assert.True(Entity<Payment>(model).FindProperty(nameof(Payment.Status))!.IsConcurrencyToken);
    }

    [Fact]
    public void Check_constraints_exist_on_workout_sets_and_reviews()
    {
        using var context = CreateContext();
        var model = DesignTimeModel(context);

        var workoutSetChecks = Entity<WorkoutSet>(model).GetCheckConstraints().ToList();
        var reviewChecks = Entity<Review>(model).GetCheckConstraints().ToList();

        var unilateral = Assert.Single(workoutSetChecks);
        Assert.Equal(WorkoutSetConfiguration.UnilateralCheckName, unilateral.Name);
        // NULL must be rejected explicitly: a CHECK passes when its result is UNKNOWN, so "NULL >= 1" alone would let it through.
        Assert.Contains("[RepsLeft] IS NOT NULL AND [RepsLeft] >= 1", unilateral.Sql);
        Assert.Contains("[RepsRight] IS NOT NULL AND [RepsRight] >= 1", unilateral.Sql);
        Assert.Contains("[RepsLeft] IS NULL AND [RepsRight] IS NULL", unilateral.Sql);

        var rating = Assert.Single(reviewChecks);
        Assert.Equal("[Rating] BETWEEN 1 AND 5", rating.Sql);
    }

    [Fact]
    public void A_plan_set_upper_rep_limit_is_optional_and_checked_against_the_lower_one()
    {
        using var context = CreateContext();
        var model = DesignTimeModel(context);
        var set = Entity<PlanExerciseSet>(model);

        Assert.True(set.FindProperty(nameof(PlanExerciseSet.TargetRepsMax))!.IsNullable);
        Assert.False(set.FindProperty(nameof(PlanExerciseSet.TargetReps))!.IsNullable);
        var check = Assert.Single(set.GetCheckConstraints());
        Assert.Equal(PlanExerciseSetConfiguration.RepsRangeCheckName, check.Name);
        Assert.Equal("[TargetRepsMax] IS NULL OR [TargetRepsMax] >= [TargetReps]", check.Sql);
    }

    [Fact]
    public void Users_have_the_columns_the_recommender_and_logout_need()
    {
        using var context = CreateContext();
        var model = DesignTimeModel(context);
        var user = Entity<User>(model);

        Assert.NotNull(user.FindProperty(nameof(User.HeightCm)));
        Assert.NotNull(user.FindProperty(nameof(User.TokenVersion)));
        Assert.NotNull(user.FindProperty(nameof(User.PasswordHash)));
        Assert.NotNull(user.FindProperty(nameof(User.PasswordSalt)));
        Assert.True(user.FindProperty(nameof(User.HeightCm))!.IsNullable);
        Assert.True(user.FindProperty(nameof(User.Gender))!.IsNullable);
        Assert.True(user.FindProperty(nameof(User.DateOfBirth))!.IsNullable);
    }

    [Fact]
    public void Model_snapshot_matches_the_migrations()
    {
        using var context = CreateContext();

        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void A_workout_exercise_keeps_its_row_when_the_plan_exercise_it_came_from_is_deleted()
    {
        using var context = CreateContext();
        var model = DesignTimeModel(context);

        var foreignKey = Entity<WorkoutLogExercise>(model).GetForeignKeys()
            .Single(key => key.PrincipalEntityType.ClrType == typeof(PlanExercise));

        Assert.Equal(DeleteBehavior.SetNull, foreignKey.DeleteBehavior);
        Assert.Equal(nameof(WorkoutLogExercise.PlanExerciseId), foreignKey.Properties.Single().Name);
        Assert.True(foreignKey.Properties.Single().IsNullable);
    }
}
