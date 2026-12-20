using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class PlanConfiguration : IEntityTypeConfiguration<Plan>
{
    public const string OwnerCheckName = "CK_Plans_Owner";

    // Exactly two shapes: a trainer plan, or a client's own plan that is never sold, published or a template.
    public const string OwnerCheckSql =
        "([TrainerId] IS NOT NULL AND [OwnerClientId] IS NULL AND [DurationWeeks] IS NOT NULL) "
        + "OR ([TrainerId] IS NULL AND [OwnerClientId] IS NOT NULL AND [DurationWeeks] IS NULL "
        + "AND [IsTemplate] = 0 AND [IsPublished] = 0 AND [Price] = 0 AND [SourcePlanId] IS NULL)";

    public void Configure(EntityTypeBuilder<Plan> builder)
    {
        builder.ToTable("Plans", table => table.HasCheckConstraint(OwnerCheckName, OwnerCheckSql));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(FieldLengths.Name);
        builder.Property(x => x.Description).HasMaxLength(FieldLengths.Description);
        builder.Property(x => x.ImagePath).HasMaxLength(FieldLengths.FilePath);
        builder.Property(x => x.Price).HasPrecision(ColumnPrecision.MoneyPrecision, ColumnPrecision.MoneyScale);
        builder.HasOne(x => x.Trainer).WithMany().HasForeignKey(x => x.TrainerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.OwnerClientId);
        builder.HasOne(x => x.SplitType).WithMany().HasForeignKey(x => x.SplitTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.SourcePlan).WithMany().HasForeignKey(x => x.SourcePlanId).OnDelete(DeleteBehavior.Restrict);
    }
}
