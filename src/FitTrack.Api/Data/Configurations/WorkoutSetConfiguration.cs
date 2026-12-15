using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class WorkoutSetConfiguration : IEntityTypeConfiguration<WorkoutSet>
{
    public const string UnilateralCheckName = "CK_WorkoutSets_Unilateral";

    public void Configure(EntityTypeBuilder<WorkoutSet> builder)
    {
        builder.ToTable("WorkoutSets", table => table.HasCheckConstraint(
            UnilateralCheckName,
            "([IsUnilateral] = 1 AND [RepsLeft] IS NOT NULL AND [RepsLeft] >= 1 AND [RepsRight] IS NOT NULL AND [RepsRight] >= 1) " +
            "OR ([IsUnilateral] = 0 AND [RepsLeft] IS NULL AND [RepsRight] IS NULL)"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.WeightKg).HasPrecision(ColumnPrecision.WeightPrecision, ColumnPrecision.WeightScale);
        builder.HasOne(x => x.WorkoutLogExercise).WithMany(x => x.Sets).HasForeignKey(x => x.WorkoutLogExerciseId).OnDelete(DeleteBehavior.Cascade);
    }
}
