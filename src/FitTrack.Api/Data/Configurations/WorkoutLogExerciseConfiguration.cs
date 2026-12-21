using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class WorkoutLogExerciseConfiguration : IEntityTypeConfiguration<WorkoutLogExercise>
{
    public void Configure(EntityTypeBuilder<WorkoutLogExercise> builder)
    {
        builder.ToTable("WorkoutLogExercises");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.WorkoutLog).WithMany(x => x.Exercises).HasForeignKey(x => x.WorkoutLogId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Exercise).WithMany().HasForeignKey(x => x.ExerciseId).OnDelete(DeleteBehavior.Restrict);
        // A plan edit may remove a plan exercise that finished workouts started from: the reference is cleared, the log stays.
        builder.HasOne<PlanExercise>().WithMany().HasForeignKey(x => x.PlanExerciseId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(x => x.PlanExerciseId);
    }
}
