using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class UserGoalConfiguration : IEntityTypeConfiguration<UserGoal>
{
    public void Configure(EntityTypeBuilder<UserGoal> builder)
    {
        builder.ToTable("UserGoals", table => table.HasCheckConstraint(
            "CK_UserGoals_TargetBothOrNeither",
            "([TargetWeightKg] IS NULL AND [TargetDate] IS NULL) OR ([TargetWeightKg] IS NOT NULL AND [TargetDate] IS NOT NULL)"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TargetWeightKg).HasPrecision(ColumnPrecision.WeightPrecision, ColumnPrecision.WeightScale);
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.UserId)
            .IsUnique()
            .HasFilter("[IsCurrent] = 1");
    }
}
