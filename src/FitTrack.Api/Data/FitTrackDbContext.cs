using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace FitTrack.Api.Data;

public class FitTrackDbContext(DbContextOptions<FitTrackDbContext> options) : DbContext(options)
{
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<TrainerVerification> TrainerVerifications => Set<TrainerVerification>();
    public DbSet<MuscleGroup> MuscleGroups => Set<MuscleGroup>();
    public DbSet<EquipmentType> EquipmentTypes => Set<EquipmentType>();
    public DbSet<SplitType> SplitTypes => Set<SplitType>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<PlanWorkout> PlanWorkouts => Set<PlanWorkout>();
    public DbSet<PlanExercise> PlanExercises => Set<PlanExercise>();
    public DbSet<PlanExerciseSet> PlanExerciseSets => Set<PlanExerciseSet>();
    public DbSet<ClientPlan> ClientPlans => Set<ClientPlan>();
    public DbSet<ClientPlanStatusChange> ClientPlanStatusChanges => Set<ClientPlanStatusChange>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<WorkoutLog> WorkoutLogs => Set<WorkoutLog>();
    public DbSet<WorkoutLogStatusChange> WorkoutLogStatusChanges => Set<WorkoutLogStatusChange>();
    public DbSet<WorkoutLogExercise> WorkoutLogExercises => Set<WorkoutLogExercise>();
    public DbSet<WorkoutSet> WorkoutSets => Set<WorkoutSet>();
    public DbSet<HealthLog> HealthLogs => Set<HealthLog>();
    public DbSet<UserGoal> UserGoals => Set<UserGoal>();
    public DbSet<CalorieRecommendation> CalorieRecommendations => Set<CalorieRecommendation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<News> News => Set<News>();
    public DbSet<PasswordResetCode> PasswordResetCodes => Set<PasswordResetCode>();

    // SQL Server returns datetime2 values with Kind Unspecified, which System.Text.Json writes without a trailing Z.
    // Every stored DateTime is UTC, so mark it as such on read and the API serializes it with Z.
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FitTrackDbContext).Assembly);
    }

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
