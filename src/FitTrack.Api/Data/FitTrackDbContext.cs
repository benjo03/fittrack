using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;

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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FitTrackDbContext).Assembly);
    }
}
