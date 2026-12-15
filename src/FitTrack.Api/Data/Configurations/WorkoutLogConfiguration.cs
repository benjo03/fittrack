using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class WorkoutLogConfiguration : IEntityTypeConfiguration<WorkoutLog>
{
    public void Configure(EntityTypeBuilder<WorkoutLog> builder)
    {
        builder.ToTable("WorkoutLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(FieldLengths.Name);
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ClientPlan).WithMany().HasForeignKey(x => x.ClientPlanId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.PlanWorkout).WithMany().HasForeignKey(x => x.PlanWorkoutId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.UserId)
            .IsUnique()
            .HasFilter($"[Status] = {(int)WorkoutLogStatus.InProgress}");
    }
}
