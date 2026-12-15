using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class PlanWorkoutConfiguration : IEntityTypeConfiguration<PlanWorkout>
{
    public void Configure(EntityTypeBuilder<PlanWorkout> builder)
    {
        builder.ToTable("PlanWorkouts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(FieldLengths.Name);
        builder.HasOne(x => x.Plan).WithMany(x => x.Workouts).HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Cascade);
    }
}
