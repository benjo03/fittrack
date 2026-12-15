using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class PlanExerciseSetConfiguration : IEntityTypeConfiguration<PlanExerciseSet>
{
    public void Configure(EntityTypeBuilder<PlanExerciseSet> builder)
    {
        builder.ToTable("PlanExerciseSets");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.PlanExercise).WithMany(x => x.Sets).HasForeignKey(x => x.PlanExerciseId).OnDelete(DeleteBehavior.Cascade);
    }
}
